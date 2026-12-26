# CycleArc promo video, V3

A 34-second film in one uncut camera move: 2560×1440, 60 fps, H.264 High + AAC stereo, about −14 LUFS. It is made from CycleArc 0.17.0 (`fe13d4b`), in English and the dark theme.

The published copies are in `frozenvoice/frozenvoice-assets` under `cyclearc/site-v3/` at commit `80c8e21`, for the [CycleArc page on dtype.one](https://dtype.one/en/projects/cyclearc). V1 and V2 stay as they are, one folder up.

## The film

One ring runs through it: the number it leaves behind sits in the taskbar, opens the popup, splits into the widget's three rings, shrinks into the mini widget, runs out, refills and closes as the mark.

| Time | Picture | Words |
| --- | --- | --- |
| 0:00 | One ring, three accounts: 12 %, 24 %, 72 % | left on Cursor / Codex / Claude |
| 0:04 | The ring goes, its number stays in the taskbar | Right in your taskbar. |
| 0:05.5 | A click opens the popup; three more change the account | One click for the full picture. |
| 0:12 | The popup's small rings land as the desktop widget | Every account, side by side. |
| 0:16 | The widget's own button makes it the mini widget; pointing previews an account, clicking switches | Or just this much. / Point to peek. Click to switch. |
| 0:22 | All four surfaces follow one click | Always in sync. |
| 0:24 | Claude's five hours run from 72 % to 0 %, then reset | Down to the last percent. / And back again. |
| 0:30 | The full ring opens into the mark | CycleArc. Know what’s left. |

`timeline.js` holds every one of these moments and words. The picture, the sound, the key frames, the poster (23.98 s) and the site's chapters all read from it.

## Files

| File | Role |
| --- | --- |
| `capture/` | WPF host (`CycleArc.PromoCaptureV3`). Loads the production views with startup overridden, binds the sample accounts and writes one PNG per state, plus `scene.js`: sizes, ring and button positions, colours and values |
| `capture/Sample.cs` | The only place the sample values are written |
| `timeline.js` | Times and words |
| `engine.js` | WebGL 2 stage: camera, lens and motion blur, rings, shadows, light, lettering |
| `film.js` | The film, and the site's still pictures |
| `soundtrack.cjs` | Synthesizes music and interface sounds from the timeline. No third-party audio |
| `render.cjs`, `index.html` | Draw the frames in headless Chrome and hand them to ffmpeg |

## Rebuild

Needs Windows, the .NET 10 SDK, Node.js, Chrome or Edge, a GPU, and ffmpeg with libx264, zscale and libwebp on PATH.

```powershell
cd demo/promo
npm install
dotnet run --project v3/capture -c Release -- .capture/v3   # stills and scene.js
node v3/soundtrack.cjs                                       # .capture/v3-out/soundtrack.wav
node v3/render.cjs --preview                                 # cyclearc-promo-v3-preview.mp4
node v3/render.cjs --samples 256                             # cyclearc-promo-v3.mp4, the delivery
node v3/render.cjs --pictures --samples 256                  # .capture/v3-out/pictures/*.png for the site
```

`--stills 5.5,23.98` writes single frames, `--sheet 0.5` a contact sheet, `--from 11 --to 13` a part. `--samples` is how many finished pictures are averaged into a frame, over the open shutter, the lens and the pixel; 256 is what the published film uses. On an RTX 5080 the whole film takes about three minutes.

Everything lands in git-ignored places: `.capture/` and `cyclearc-promo*.mp4`. Make the film and the site's pictures from the same capture: the Codex estimate ("Runs out around 11:05 AM") can fall a minute either way depending on the second it was captured.

## Sample accounts

| Account | Left | Reset | Also shown |
| --- | --- | --- | --- |
| Codex | 24 % of 5 hours | 1:14 PM, in 2h 50m | Weekly 48 %, 840 credits, 2 reset credits; runs out before its reset |
| Claude | 72 % of 5 hours | 12:38 PM, in 2h 14m | Weekly 65 %, 1 reset credit; on track |
| Cursor | 12 % of Cursor Models | Dec 31, in 4d 5h | Other Models 59 % |

The clock says 10:24 AM on 12/27/2026. All of it is invented. The host never reads accounts, settings, caches or credentials, never signs in and never starts a refresh. It reads back every text it renders and stops if one is not English, holds an address outside example.com or a name from the computer it runs on.

## What is real, what is added

- Real: every CycleArc surface is the production WPF view, rendered at up to twelve times its size: the tray number, the popup, both widget layouts, the mini widget with its previews and tools, and all 73 states between 72 % and 0 %. Ring colours follow actual usage as in the app. The switch between accounts in the mini widget is the app's own animation, captured frame by frame. Pointer targets come from the captured layout.
- Added: the taskbar strip and its icons, the pointer, the camera, light and shadows, captions, the large opening ring, the dial of a hundred marks, the rings' flight from the popup to the widget, the closing mark and the sound. Waiting is shortened; the five hours pass in about four seconds.
- The last scene sets the four surfaces side by side. On a desktop the widget is either full size or mini, not both.
- The stacked widget in that scene and in the site's tall picture is the app's own layout for a narrow screen. The app chooses it from the width it has; there is no setting for it.

## Encoding

The film is mostly a dark wall with soft light, the hardest thing for eight bits. Frames leave the page with ten bits a colour and are dithered on the way down, brightness and colour alike. The encoder is tuned for grain and weighted towards the dark so that it keeps the dither: with the usual settings the file is 4 MB smaller and the wall breaks into visible steps. `--master` writes the untouched frames (several GB) for comparing settings.

After a render, look at a contact sheet made from the finished file, and measure that file rather than the soundtrack:

```powershell
ffprobe -v error -show_streams cyclearc-promo-v3.mp4
ffmpeg -hide_banner -i cyclearc-promo-v3.mp4 -af ebur128=peak=true -vn -f null -
```
