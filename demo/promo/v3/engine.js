// The V3 film's renderer: flat pictures in one 3D space, drawn many times per frame.
//
// Every frame is the average of dozens of complete pictures, each taken at a slightly different
// moment, through a slightly different point of the lens and a slightly different place in the
// pixel. Motion blur, depth of field and edge smoothing all come out of that one average, in
// linear light, so nothing is a filter laid over the product's own pixels.
//
// Units: x right, y down, z towards the viewer, in the app's own DIP. `scale` is pixels per DIP
// at the camera's target, for a 2560 x 1440 frame; a preview renders the same frame smaller.
(function () {
  'use strict';

  const WIDTH = 2560, HEIGHT = 1440;
  const FOV = 28 * Math.PI / 180;
  const LENS = HEIGHT / 2 / Math.tan(FOV / 2);
  const TAU = Math.PI * 2;

  const clamp = (value, low = 0, high = 1) => Math.min(high, Math.max(low, value));
  const mix = (from, to, part) => from + (to - from) * part;
  const linear = value => value <= 0.04045 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4;
  /// '#RRGGBB' as linear light.
  const color = hex => [1, 3, 5].map(at => linear(parseInt(hex.slice(at, at + 2), 16) / 255));
  const blend = (a, b, part) => a.map((value, at) => mix(value, b[at], part));

  // ---- Shaders ------------------------------------------------------------------------------

  const VERTEX = `#version 300 es
    layout(std140) uniform Shot { mat3 view; vec4 target; vec4 lens; vec4 frame; };
    layout(location = 0) in vec2 corner;
    uniform vec4 rect;      // the quad inside its own plane
    uniform vec3 origin;    // where that plane's zero is
    uniform vec4 pose;      // plane scale, turn (cos, sin), unused
    uniform vec2 soft;      // this element's own defocus, in clip units
    out vec2 at;
    out vec2 uv;
    void main() {
      at = rect.xy + corner * rect.zw;
      uv = corner;
      vec2 turned = pose.x * vec2(pose.y * at.x - pose.z * at.y, pose.z * at.x + pose.y * at.y);
      vec3 p = view * (origin + vec3(turned, 0.0) - target.xyz);
      float w = 1.0 - p.z * lens.w;
      vec2 q = p.xy + lens.xy * (lens.z - p.z) * lens.w;
      gl_Position = vec4(q * frame.xy + (frame.zw + soft) * w, 0.0, w);
    }`;

  const HEAD = `#version 300 es
    precision highp float;
    in vec2 at;
    in vec2 uv;
    out vec4 result;
    uniform float alpha;
    float cover(float d, float px) { return clamp(0.5 - d / px * 1.6, 0.0, 1.0); }
    float pixel() { return 0.5 * (length(dFdx(at)) + length(dFdy(at))); }
  `;

  const SHADERS = {
    /// A captured surface, or with `mask` a white drawing used as a stencil for one colour.
    picture: HEAD + `
      uniform sampler2D image;
      uniform vec4 part;     // the piece of the image shown
      uniform vec4 tint;     // colour, and how much of it replaces the image (1 = stencil)
      uniform vec4 clip;     // x, y, right, bottom in the plane; empty when right < x
      uniform float bias;
      void main() {
        vec4 seen = texture(image, part.xy + uv * part.zw, bias);
        seen = mix(vec4(seen.rgb * tint.rgb, seen.a), vec4(tint.rgb * seen.a, seen.a), tint.a);
        float inside = 1.0;
        if (clip.z > clip.x) {
          float px = pixel();
          inside = cover(max(clip.x - at.x, at.x - clip.z), px) * cover(max(clip.y - at.y, at.y - clip.w), px);
        }
        result = seen * alpha * inside;
      }`,

    /// A ring: its track and an arc that starts at `sweep.x` and runs clockwise for `sweep.y`.
    ring: HEAD + `
      uniform vec4 circle;   // radius of the centre line, half the stroke, roundness of the ends, track opacity
      uniform vec2 sweep;
      uniform vec3 ink;
      uniform vec3 track;
      uniform vec3 inkMiddle;
      uniform vec3 inkEnd;
      uniform vec4 fade;     // brand gradient: direction, offset and strength
      uniform float shade;   // a hint of volume for the closest shots
      const float TAU = 6.28318530718;
      void main() {
        float px = pixel();
        float reach = length(at);
        float band = abs(reach - circle.x) - circle.y;
        float along = mod(atan(at.x, -at.y) - sweep.x, TAU);
        float inside = cover(band, px);
        float ends;
        if (sweep.y >= TAU - 0.0001) ends = band;
        else if (sweep.y <= 0.0001 && circle.z < 0.5) ends = 1e6;
        else {
          vec2 a = circle.x * vec2(sin(sweep.x), -cos(sweep.x));
          vec2 b = circle.x * vec2(sin(sweep.x + sweep.y), -cos(sweep.x + sweep.y));
          float round = min(length(at - a), length(at - b)) - circle.y;
          float past = min(TAU - along, along - sweep.y) * reach;
          float butt = max(band, past);
          ends = along <= sweep.y ? band : mix(butt, round, circle.z);
          if (along <= sweep.y && circle.z < 0.5) ends = max(band, -min(along, sweep.y - along) * reach);
        }
        float arc = cover(ends, px);
        float t = clamp(dot(at / circle.x, fade.xy) + fade.z, 0.0, 1.0);
        vec3 rainbow = t < 0.48 ? mix(ink, inkMiddle, t / 0.48) : mix(inkMiddle, inkEnd, (t - 0.48) / 0.52);
        vec3 lit = mix(ink, rainbow, fade.w);
        float over = clamp((reach - circle.x) / circle.y, -1.0, 1.0);
        lit *= 1.0 + shade * (0.55 * (1.0 - over * over) - 0.45);
        float under = inside * circle.w;
        result = vec4(mix(track * under, lit, arc), under + (1.0 - under) * arc) * alpha;
      }`,

    /// One hundred marks around a ring, one for every percent; the ones still left are lit.
    dial: HEAD + `
      uniform vec4 reachOf;  // inner radius, outer radius, half width, how much longer every tenth is
      uniform vec4 lit;      // colour and opacity of what is left
      uniform vec4 unlit;
      uniform vec3 state;    // how much is left (0..1), lit edge softness, how many marks exist yet (0..1)
      const float TAU = 6.28318530718;
      void main() {
        float px = pixel();
        float turn = mod(atan(at.x, -at.y) / TAU, 1.0) * 100.0;
        float mark = floor(turn + 0.5);
        float side = (turn - mark) / 100.0 * TAU * length(at);
        mark = mod(mark, 100.0);
        float tenth = mod(mark, 10.0) < 0.5 ? 1.0 : 0.0;
        float outer = reachOf.y + tenth * reachOf.w;
        float d = max(abs(side) - reachOf.z, max(reachOf.x - length(at), length(at) - outer));
        float shown = cover(d, px) * step(mark, state.z * 100.0 + 0.001);
        float on = clamp((state.x * 100.0 - mark) / max(state.y, 0.001) + 0.5, 0.0, 1.0) * step(0.001, state.x);
        result = mix(vec4(unlit.rgb, 1.0) * unlit.a, vec4(lit.rgb, 1.0) * lit.a, on) * shown * alpha;
      }`,

    /// The soft shadow of a rounded box.
    shadow: HEAD + `
      uniform vec4 box;      // half width, half height, corner radius, softness
      vec2 tail(vec2 x) { vec2 s = sign(x), a = abs(x); x = 1.0 + (0.278393 + (0.230389 + 0.078108 * (a * a)) * a) * a; x *= x; return s - s / (x * x); }
      void main() {
        vec2 q = abs(at) - box.xy + box.z;
        float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - box.z;
        vec2 span = tail(vec2(d, d + 2.0 * min(box.x, box.y)) * (0.7071 / box.w));
        result = vec4(0.0, 0.0, 0.0, 0.5 * (span.y - span.x)) * alpha;
      }`,

    /// The matt wall everything hangs in front of, lit by the ring.
    wall: HEAD + `
      uniform vec3 base;
      uniform vec4 lamp[4];       // x, y, radius, strength
      uniform vec3 lampColor[4];
      void main() {
        vec3 seen = base;
        for (int i = 0; i < 4; i++) {
          float d = length(at - lamp[i].xy) / lamp[i].z;
          seen += lampColor[i] * lamp[i].w * (0.72 * exp(-d * d * 1.7) + 0.28 / (1.0 + d * d * d * 2.2));
        }
        result = vec4(seen, 1.0) * alpha;
      }`
  };

  const SCREEN = `#version 300 es
    layout(location = 0) in vec2 corner;
    void main() { gl_Position = vec4(corner * 2.0 - 1.0, 0.0, 1.0); }`;
  const PREPARE = `#version 300 es
    precision highp float;
    uniform sampler2D image;
    out vec4 result;
    vec3 linear(vec3 c) { return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c)); }
    void main() {
      vec4 seen = texelFetch(image, ivec2(gl_FragCoord.xy), 0);
      result = vec4(linear(seen.rgb) * seen.a, seen.a);
    }`;
  const GATHER = `#version 300 es
    precision highp float;
    uniform sampler2D image;
    uniform float share;
    out vec4 result;
    void main() { result = texelFetch(image, ivec2(gl_FragCoord.xy), 0) * share; }`;
  const FINISH = `#version 300 es
    precision highp float;
    uniform sampler2D image;
    uniform ivec2 size;
    uniform bool flip;
    uniform float levels;
    out vec4 result;
    vec3 gamma(vec3 c) { return mix(c * 12.92, 1.055 * pow(max(c, 1e-9), vec3(1.0 / 2.4)) - 0.055, step(0.0031308, c)); }
    float noise(vec2 p) { return fract(52.9829189 * fract(dot(p, vec2(0.06711056, 0.00583715)))); }
    void main() {
      ivec2 p = ivec2(gl_FragCoord.xy);
      if (flip) p.y = size.y - 1 - p.y;
      vec3 seen = gamma(clamp(texelFetch(image, p, 0).rgb, 0.0, 1.0));
      // Half a level of ordered noise keeps the dark gradients from breaking into steps: one grey for
      // the eight bits this ends in, and one for each colour for the bits it is handed over in.
      vec2 q = vec2(p);
      vec3 fine = vec3(noise(q + vec2(11.0, 53.0)), noise(q + vec2(47.0, 17.0)), noise(q + vec2(19.0, 71.0))) - 0.5;
      result = vec4(seen + (noise(q) - 0.5) / 255.0 + fine / levels, 1.0);
    }`;

  // ---- Stage --------------------------------------------------------------------------------

  class Stage {
    constructor(canvas, { width = WIDTH, height = HEIGHT, samples = 64, shutter = 0.65 } = {}) {
      Object.assign(this, { canvas, width, height, samples, shutter });
      canvas.width = width;
      canvas.height = height;
      const gl = this.gl = canvas.getContext('webgl2', { alpha: false, antialias: false, depth: false, powerPreference: 'high-performance', preserveDrawingBuffer: true });
      if (!gl) throw new Error('WebGL 2 is not available.');
      for (const needed of ['EXT_color_buffer_float', 'EXT_float_blend']) if (!gl.getExtension(needed)) throw new Error(needed + ' is not available.');
      this.anisotropy = gl.getExtension('EXT_texture_filter_anisotropic');
      this.textures = {};
      this.programs = {};
      for (const [name, source] of Object.entries(SHADERS)) this.programs[name] = this.program(VERTEX, source);
      this.prepare = this.program(SCREEN, PREPARE);
      this.gather = this.program(SCREEN, GATHER);
      this.finish = this.program(SCREEN, FINISH);

      this.quad = gl.createVertexArray();
      gl.bindVertexArray(this.quad);
      gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer());
      gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([0, 0, 1, 0, 0, 1, 1, 1]), gl.STATIC_DRAW);
      gl.enableVertexAttribArray(0);
      gl.vertexAttribPointer(0, 2, gl.FLOAT, false, 0, 0);

      this.shot = gl.createBuffer();
      gl.bindBuffer(gl.UNIFORM_BUFFER, this.shot);
      gl.bufferData(gl.UNIFORM_BUFFER, 96, gl.DYNAMIC_DRAW);
      gl.bindBufferBase(gl.UNIFORM_BUFFER, 0, this.shot);

      this.once = this.target(gl.RGBA16F, gl.HALF_FLOAT);
      this.sum = this.target(gl.RGBA32F, gl.FLOAT);
      this.out = this.target(gl.RGB10_A2, gl.UNSIGNED_INT_2_10_10_10_REV);
      this.pixels = new Uint32Array(width * height);
      gl.disable(gl.DEPTH_TEST);
      gl.disable(gl.CULL_FACE);
      this.plan();
    }

    /// Where every sample looks from: time, lens and pixel are spread evenly but independently.
    plan() {
      const count = this.samples, order = [...Array(count).keys()];
      const shuffled = seed => {
        const list = order.slice();
        let state = seed;
        for (let at = count - 1; at > 0; at--) {
          state = (state * 1103515245 + 12345) & 0x7fffffff;
          const other = state % (at + 1);
          [list[at], list[other]] = [list[other], list[at]];
        }
        return list;
      };
      const lens = shuffled(7), pixel = shuffled(41);
      this.looks = order.map(at => {
        const radius = Math.sqrt((lens[at] + 0.5) / count), angle = lens[at] * 2.399963229728653;
        const place = [(0.5 + pixel[at] * 0.7548776662466927) % 1 - 0.5, (0.5 + pixel[at] * 0.5698402909980532) % 1 - 0.5];
        return { time: (at + 0.5) / count - 0.5, lens: [radius * Math.cos(angle), radius * Math.sin(angle)], pixel: place };
      });
      // Dozens of jittered looks already smooth a texture, so read a sharper level than one look would.
      this.bias = -clamp(Math.log2(count) / 2 - 1, 0, 2.2);
    }

    program(vertex, fragment) {
      const { gl } = this, program = gl.createProgram();
      for (const [type, source] of [[gl.VERTEX_SHADER, vertex], [gl.FRAGMENT_SHADER, fragment]]) {
        const shader = gl.createShader(type);
        gl.shaderSource(shader, source);
        gl.compileShader(shader);
        if (!gl.getShaderParameter(shader, gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(shader));
        gl.attachShader(program, shader);
      }
      gl.linkProgram(program);
      if (!gl.getProgramParameter(program, gl.LINK_STATUS)) throw new Error(gl.getProgramInfoLog(program));
      const block = gl.getUniformBlockIndex(program, 'Shot');
      if (block !== gl.INVALID_INDEX) gl.uniformBlockBinding(program, block, 0);
      const at = {};
      for (let index = 0; index < gl.getProgramParameter(program, gl.ACTIVE_UNIFORMS); index++) {
        const { name } = gl.getActiveUniform(program, index), place = gl.getUniformLocation(program, name);
        if (place) at[name.replace('[0]', '')] = place;
      }
      return { program, at };
    }

    target(format, type) {
      const { gl } = this, texture = gl.createTexture(), buffer = gl.createFramebuffer();
      gl.bindTexture(gl.TEXTURE_2D, texture);
      gl.texStorage2D(gl.TEXTURE_2D, 1, format, this.width, this.height);
      for (const side of [gl.TEXTURE_MIN_FILTER, gl.TEXTURE_MAG_FILTER]) gl.texParameteri(gl.TEXTURE_2D, side, gl.NEAREST);
      gl.bindFramebuffer(gl.FRAMEBUFFER, buffer);
      gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, texture, 0);
      if (gl.checkFramebufferStatus(gl.FRAMEBUFFER) !== gl.FRAMEBUFFER_COMPLETE) throw new Error('A render target is incomplete.');
      return { texture, buffer };
    }

    // ---- Pictures ---------------------------------------------------------------------------

    /// Uploads straight-alpha sRGB pixels and keeps them as premultiplied linear light with mipmaps.
    texture(source, width, height) {
      const { gl } = this, raw = gl.createTexture(), texture = gl.createTexture(), buffer = gl.createFramebuffer();
      gl.pixelStorei(gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL, false);
      gl.pixelStorei(gl.UNPACK_COLORSPACE_CONVERSION_WEBGL, gl.NONE);
      gl.bindTexture(gl.TEXTURE_2D, raw);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.NEAREST);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.NEAREST);
      gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA8, gl.RGBA, gl.UNSIGNED_BYTE, source);

      gl.bindTexture(gl.TEXTURE_2D, texture);
      gl.texStorage2D(gl.TEXTURE_2D, Math.floor(Math.log2(Math.max(width, height))) + 1, gl.SRGB8_ALPHA8, width, height);
      gl.bindFramebuffer(gl.FRAMEBUFFER, buffer);
      gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, texture, 0);
      gl.viewport(0, 0, width, height);
      gl.disable(gl.BLEND);
      gl.useProgram(this.prepare.program);
      gl.bindTexture(gl.TEXTURE_2D, raw);
      gl.uniform1i(this.prepare.at.image, 0);
      gl.drawArrays(gl.TRIANGLE_STRIP, 0, 4);
      gl.bindFramebuffer(gl.FRAMEBUFFER, null);

      gl.bindTexture(gl.TEXTURE_2D, texture);
      gl.generateMipmap(gl.TEXTURE_2D);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
      for (const side of [gl.TEXTURE_WRAP_S, gl.TEXTURE_WRAP_T]) gl.texParameteri(gl.TEXTURE_2D, side, gl.CLAMP_TO_EDGE);
      if (this.anisotropy) gl.texParameterf(gl.TEXTURE_2D, this.anisotropy.TEXTURE_MAX_ANISOTROPY_EXT, 8);
      gl.deleteTexture(raw);
      gl.deleteFramebuffer(buffer);
      this.current = null;
      return { texture, width, height };
    }

    async load(name, url) {
      const answer = await fetch(url);
      if (!answer.ok) throw new Error(`${url} is missing.`);
      const bitmap = await createImageBitmap(await answer.blob(), { premultiplyAlpha: 'none', colorSpaceConversion: 'none' });
      this.textures[name] = this.texture(bitmap, bitmap.width, bitmap.height);
      bitmap.close();
    }

    /// A drawing of our own, in plane units; `density` is its pixels per unit.
    drawing(name, width, height, density, draw) {
      const canvas = new OffscreenCanvas(Math.ceil(width * density), Math.ceil(height * density));
      const pen = canvas.getContext('2d');
      pen.scale(density, density);
      draw(pen);
      const data = pen.getImageData(0, 0, canvas.width, canvas.height);
      this.textures[name] = Object.assign(this.texture(data, canvas.width, canvas.height), { across: canvas.width / density, tall: canvas.height / density });
    }

    /// One line of lettering, measured glyph by glyph so each can move on its own. Units: em.
    line(text, { family = '"Segoe UI Variable Display", "Segoe UI"', weight = 600, tracking = 0, density = 220, kerning = 'auto' } = {}) {
      const key = [text, family, weight, tracking, kerning].join('|');
      if (this.textures[key]) return this.textures[key];
      const probe = new OffscreenCanvas(8, 8).getContext('2d');
      const font = `${weight} ${density}px ${family}`;
      probe.font = font;
      probe.fontKerning = kerning;
      probe.letterSpacing = tracking * density + 'px';
      const letters = [...text], edges = letters.map((_, at) => probe.measureText(letters.slice(0, at).join('')).width / density);
      const width = probe.measureText(text).width / density;
      const pad = 0.16, up = 1.05, down = 0.35;
      this.drawing(key, width + pad * 2, up + down, density, pen => {
        pen.setTransform(1, 0, 0, 1, 0, 0);
        pen.font = font;
        pen.fontKerning = kerning;
        pen.letterSpacing = tracking * density + 'px';
        pen.fillStyle = '#fff';
        pen.fillText(text, pad * density, up * density);
      });
      return Object.assign(this.textures[key], {
        width, up, down, pad,
        letters: letters.map((letter, at) => ({
          letter, start: edges[at], advance: (at + 1 < letters.length ? edges[at + 1] : width) - edges[at],
          from: at ? edges[at] : -pad, to: at + 1 < letters.length ? edges[at + 1] : width + pad
        }))
      });
    }

    // ---- Frames -----------------------------------------------------------------------------

    /// Renders the frame at `time` and leaves it in `out`. `now` is that time itself: what a screen
    /// shows changes between frames, so only movement is spread over the open shutter.
    frame(time, fps, draw) {
      const { gl } = this;
      this.now = time + 1e-6;
      gl.bindFramebuffer(gl.FRAMEBUFFER, this.sum.buffer);
      gl.clearColor(0, 0, 0, 0);
      gl.clear(gl.COLOR_BUFFER_BIT);
      gl.viewport(0, 0, this.width, this.height);
      gl.bindVertexArray(this.quad);
      for (const look of this.looks) {
        gl.bindFramebuffer(gl.FRAMEBUFFER, this.once.buffer);
        gl.clear(gl.COLOR_BUFFER_BIT);
        gl.enable(gl.BLEND);
        gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA);
        this.look = look;
        this.current = null;
        draw(this, Math.max(0, time + look.time * this.shutter / fps));

        gl.bindFramebuffer(gl.FRAMEBUFFER, this.sum.buffer);
        gl.blendFunc(gl.ONE, gl.ONE);
        gl.useProgram(this.gather.program);
        gl.bindTexture(gl.TEXTURE_2D, this.once.texture);
        gl.uniform1i(this.gather.at.image, 0);
        gl.uniform1f(this.gather.at.share, 1 / this.samples);
        gl.drawArrays(gl.TRIANGLE_STRIP, 0, 4);
      }
      gl.disable(gl.BLEND);
      this.resolve(this.out.buffer, true, 1023);
    }

    resolve(buffer, flip, levels) {
      const { gl } = this;
      gl.bindFramebuffer(gl.FRAMEBUFFER, buffer);
      gl.useProgram(this.finish.program);
      gl.bindTexture(gl.TEXTURE_2D, this.sum.texture);
      gl.uniform1i(this.finish.at.image, 0);
      gl.uniform1i(this.finish.at.flip, flip ? 1 : 0);
      gl.uniform2i(this.finish.at.size, this.width, this.height);
      gl.uniform1f(this.finish.at.levels, levels);
      gl.drawArrays(gl.TRIANGLE_STRIP, 0, 4);
      this.current = null;
    }

    /// The finished frame as rows from the top, ten bits a colour: ffmpeg calls it x2bgr10le.
    read() {
      const { gl } = this;
      gl.bindFramebuffer(gl.FRAMEBUFFER, this.out.buffer);
      gl.readPixels(0, 0, this.width, this.height, gl.RGBA, gl.UNSIGNED_INT_2_10_10_10_REV, this.pixels);
      return this.pixels;
    }

    show() { this.resolve(null, false, 1e9); }

    // ---- Camera -----------------------------------------------------------------------------

    /// Looks at a point in the space. `aperture` is the blur in pixels a lens this wide would give
    /// something infinitely far away; `focus` is the point that stays sharp.
    world({ x, y, z = 0, scale, yaw = 0, pitch = 0, roll = 0, aperture = 0, focus = null }) {
      const [cy, sy] = [Math.cos(yaw), Math.sin(yaw)], [cp, sp] = [Math.cos(pitch), Math.sin(pitch)], [cr, sr] = [Math.cos(roll), Math.sin(roll)];
      // Rows of roll * pitch * yaw.
      const a = [cy, 0, sy], b = [sp * sy, cp, -sp * cy], c = [-cp * sy, sp, cp * cy];
      const rows = [a.map((value, at) => cr * value - sr * b[at]), a.map((value, at) => sr * value + cr * b[at]), c];
      const distance = LENS / scale;
      const depth = focus ? rows[2][0] * (focus[0] - x) + rows[2][1] * (focus[1] - y) + rows[2][2] * ((focus[2] || 0) - z) : 0;
      this.camera = { x, y, z, scale, rows, distance };
      this.set(rows, [x, y, z], scale, [this.look.lens[0] * aperture / scale, this.look.lens[1] * aperture / scale, depth, 1 / distance]);
    }

    /// The frame itself, in its own 2560 x 1440 pixels.
    flat() {
      const rows = [[1, 0, 0], [0, 1, 0], [0, 0, 1]];
      this.set(rows, [WIDTH / 2, HEIGHT / 2, 0], 1, [0, 0, 0, 0]);
    }

    set(rows, target, scale, lens) {
      const { gl, look } = this;
      gl.bindBuffer(gl.UNIFORM_BUFFER, this.shot);
      gl.bufferSubData(gl.UNIFORM_BUFFER, 0, new Float32Array([
        rows[0][0], rows[1][0], rows[2][0], 0, rows[0][1], rows[1][1], rows[2][1], 0, rows[0][2], rows[1][2], rows[2][2], 0,
        target[0], target[1], target[2], 0, ...lens,
        2 * scale / WIDTH, -2 * scale / HEIGHT, 2 * look.pixel[0] / this.width, 2 * look.pixel[1] / this.height]));
    }

    /// Where a point of the space lands in the 2560 x 1440 frame, and the scale there.
    project(px, py, pz = 0) {
      const { x, y, z, scale, rows, distance } = this.camera;
      const d = [px - x, py - y, pz - z], [a, b, c] = rows.map(row => row[0] * d[0] + row[1] * d[1] + row[2] * d[2]);
      const w = 1 - c / distance;
      return { x: WIDTH / 2 + a * scale / w, y: HEIGHT / 2 + b * scale / w, scale: scale / w };
    }

    // ---- Drawing ----------------------------------------------------------------------------

    use(name, { x = 0, y = 0, z = 0, size = 1, turn = 0, rect, alpha = 1, soft = 0 }) {
      const { gl, look } = this, { program, at } = this.programs[name];
      if (this.current !== name) { gl.useProgram(program); this.current = name; }
      gl.uniform3f(at.origin, x, y, z);
      gl.uniform4f(at.pose, size, Math.cos(turn), Math.sin(turn), 0);
      gl.uniform4f(at.rect, rect[0], rect[1], rect[2], rect[3]);
      // Defocus is a radius in frame pixels, and the lens decides where in it this look falls.
      gl.uniform2f(at.soft, look.lens[0] * soft * 2 / WIDTH, look.lens[1] * soft * 2 / HEIGHT);
      gl.uniform1f(at.alpha, alpha);
      return at;
    }

    paint() { this.gl.drawArrays(this.gl.TRIANGLE_STRIP, 0, 4); }

    picture(name, options) {
      if (!(options.alpha > 0 || options.alpha === undefined)) return;
      const { gl } = this, image = typeof name === 'string' ? this.textures[name] : name;
      if (!image) throw new Error(`No picture called ${name}.`);
      const at = this.use('picture', options), { part = [0, 0, 1, 1], tint = [1, 1, 1], stencil = 0, clip = [0, 0, -1, -1] } = options;
      gl.bindTexture(gl.TEXTURE_2D, image.texture);
      gl.uniform1i(at.image, 0);
      gl.uniform4f(at.part, ...part);
      gl.uniform4f(at.tint, ...tint, stencil);
      gl.uniform4f(at.clip, ...clip);
      gl.uniform1f(at.bias, this.bias);
      this.paint();
    }

    /// `left` runs clockwise from twelve o'clock, 0..1, unless `from` says where it starts.
    ring({ r, stroke, left = 1, from = 0, round = 1, ink, track = [0, 0, 0], trackAlpha = 0, middle = ink, end = ink, fade = [0, 0, 0, 0], shade = 0, ...rest }) {
      if (rest.alpha !== undefined && rest.alpha <= 0) return;
      const { gl } = this, reach = r + stroke;
      const at = this.use('ring', { ...rest, rect: [-reach, -reach, reach * 2, reach * 2] });
      gl.uniform4f(at.circle, r, stroke / 2, round, trackAlpha);
      gl.uniform2f(at.sweep, from * TAU, clamp(left) * TAU);
      gl.uniform3f(at.ink, ...ink);
      gl.uniform3f(at.track, ...track);
      gl.uniform3f(at.inkMiddle, ...middle);
      gl.uniform3f(at.inkEnd, ...end);
      gl.uniform4f(at.fade, ...fade);
      gl.uniform1f(at.shade, shade);
      this.paint();
    }

    dial({ inner, outer, width, longer = 0, left, softness = 1, drawn = 1, lit, litAlpha = 1, unlit, unlitAlpha = 1, ...rest }) {
      if (rest.alpha !== undefined && rest.alpha <= 0) return;
      const { gl } = this, reach = outer + longer + width;
      const at = this.use('dial', { ...rest, rect: [-reach, -reach, reach * 2, reach * 2] });
      gl.uniform4f(at.reachOf, inner, outer, width / 2, longer);
      gl.uniform4f(at.lit, ...lit, litAlpha);
      gl.uniform4f(at.unlit, ...unlit, unlitAlpha);
      gl.uniform3f(at.state, left, softness, drawn);
      this.paint();
    }

    shadow({ width, height, radius, blur, ...rest }) {
      if (rest.alpha !== undefined && rest.alpha <= 0) return;
      const reach = blur * 3, at = this.use('shadow', { ...rest, rect: [-width / 2 - reach, -height / 2 - reach, width + reach * 2, height + reach * 2] });
      this.gl.uniform4f(at.box, width / 2, height / 2, radius, blur);
      this.paint();
    }

    wall({ base, lamps, ...rest }) {
      const { gl } = this, at = this.use('wall', rest);
      const four = [0, 1, 2, 3].map(index => lamps[index] || { x: 0, y: 0, radius: 1, strength: 0, color: [0, 0, 0] });
      gl.uniform3f(at.base, ...base);
      gl.uniform4fv(at.lamp, four.flatMap(({ x, y, radius, strength }) => [x, y, radius, strength]));
      gl.uniform3fv(at.lampColor, four.flatMap(lamp => lamp.color));
      this.paint();
    }

    /// Writes a line from its baseline. `letter(index, count)` may move, fade or blur each glyph;
    /// `piece` writes only that stretch of the line.
    write(line, { x, y, z = 0, size, ink, alpha = 1, soft = 0, clip, letter, piece, align = 0 }) {
      if (alpha <= 0) return;
      const { across, tall, width, up, pad, letters } = line, left = x - width * size * align;
      const draw = (from, to, dx, dy, a, blur) => this.picture(line, {
        x: left + dx * size, y: y + dy * size, z, size, alpha: alpha * a, soft: soft + blur, tint: ink, stencil: 1,
        rect: [from, -up, to - from, tall], part: [(from + pad) / across, 0, (to - from) / across, 1],
        clip: clip ? [clip[0] - dx, clip[1] - dy, clip[2] - dx, clip[3] - dy] : undefined
      });
      if (piece) { draw(piece[0], piece[1], 0, 0, 1, 0); return; }
      if (!letter) { draw(-pad, width + pad, 0, 0, 1, 0); return; }
      letters.forEach(({ from, to, letter: glyph }, index) => {
        if (glyph === ' ') return;
        const { dx = 0, dy = 0, alpha: a = 1, soft: blur = 0 } = letter(index, letters.length);
        if (a > 0) draw(from, to, dx, dy, a, blur);
      });
    }
  }

  window.Engine = { Stage, WIDTH, HEIGHT, LENS, TAU, clamp, mix, color, blend };
})();
