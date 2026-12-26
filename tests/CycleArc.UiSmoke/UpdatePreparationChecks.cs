using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using CycleArc.Services;

namespace CycleArc.UiSmoke;

/// <summary>
/// Fails each step before the update helper starts, using synthetic files in an isolated root.
/// Helper starts are fakes: no process is launched and no real installation is read.
/// </summary>
internal static class UpdatePreparationChecks
{
    private const string PackageName = "CycleArc-9.9.9-full.nupkg";

    public static void Run()
    {
        var parent = Path.GetFullPath(Path.GetTempPath());
        var root = Path.Combine(parent, "cyclearc-update-preparation-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            DiscardsFailuresBeforeStart(root);
            RechecksAfterTransientLocks(root);
            KeepsWhatItDoesNotOwn(root);
            KeepsUncertainAndVerifiedHandoffs(root);
        }
        finally
        {
            if (!Path.GetFullPath(root).StartsWith(parent, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Test cleanup escaped its temporary root.");
            Directory.Delete(root, recursive: true);
        }
        Console.WriteLine("PASS: abandoned update preparations and transient locks. Unknown, open, uncertain and verified copies are kept (synthetic files, no process launched).");
    }

    private static void DiscardsFailuresBeforeStart(string root)
    {
        var capture = new Fixture(root, "capture");
        File.Delete(Path.Combine(capture.Installation, "current", "sq.version"));
        capture.ExpectFailure<InvalidDataException>();
        capture.RequireDiscarded();

        var missing = new Fixture(root, "missing-package");
        File.Delete(missing.Package);
        missing.ExpectFailure<InvalidDataException>();
        missing.RequireDiscarded();

        var changed = new Fixture(root, "changed-package");
        var bytes = File.ReadAllBytes(changed.Package);
        bytes[^1] ^= 0xff;
        File.WriteAllBytes(changed.Package, bytes);
        changed.ExpectFailure<InvalidDataException>();
        changed.RequireDiscarded();

        var noExecutable = new Fixture(root, "no-executable", packageEntry: "lib/app/other.exe");
        noExecutable.ExpectFailure<InvalidDataException>();
        noExecutable.RequireDiscarded();

        var unwritten = new Fixture(root, "job-unwritten");
        unwritten.ExpectFailure<UnauthorizedAccessException>(
            writeJob: (_, _) => throw new UnauthorizedAccessException("synthetic denied job"));
        unwritten.RequireDiscarded();

        var partial = new Fixture(root, "job-partial");
        partial.ExpectFailure<IOException>(writeJob: (path, text) =>
        {
            File.WriteAllText(path, text[..10]);
            throw new IOException("synthetic full disk");
        });
        partial.RequireDiscarded();

        var refused = new Fixture(root, "start-refused");
        refused.ExpectFailure<Win32Exception>(startHelper: (helper, job) =>
        {
            Require(File.Exists(helper) && File.Exists(job), "The helper start did not receive a complete preparation.");
            throw new Win32Exception(5);
        });
        refused.RequireDiscarded();
    }

    private static void RechecksAfterTransientLocks(string root)
    {
        foreach (var changed in new[] { false, true })
        {
            var fixture = new Fixture(root, changed ? "changed-while-locked" : "transient-lock");
            FileStream? held = null;
            var retries = 0;
            try
            {
                fixture.ExpectFailure<IOException>(writeJob: (path, _) =>
                {
                    held = new FileStream(Path.Combine(Path.GetDirectoryName(path)!, "snapshot", "sq.version"),
                        FileMode.Open, FileAccess.Read, FileShare.Read);
                    throw new IOException("synthetic job failure");
                }, retryDelay: _ =>
                {
                    retries++;
                    var snapshot = Path.GetDirectoryName(held!.Name)!;
                    held.Dispose();
                    if (changed) File.WriteAllText(Path.Combine(snapshot, "new.txt"), "unknown");
                });
                Require(retries == 1, "Expected one recheck of the preparation after the lock was released.");
                if (changed) fixture.RequireRetained(Path.Combine("snapshot", "new.txt"));
                else fixture.RequireDiscarded();
            }
            finally { held?.Dispose(); }
        }
    }

    private static void KeepsWhatItDoesNotOwn(string root)
    {
        // Each case tampers with a finished snapshot and then fails the job write.
        var unknown = new Fixture(root, "unknown-file");
        unknown.FailJobAfter(directory => File.WriteAllText(Path.Combine(directory, "notes.txt"), "unknown"));
        unknown.RequireRetained("notes.txt");

        var nested = new Fixture(root, "unknown-snapshot-file");
        nested.FailJobAfter(directory => File.WriteAllText(Path.Combine(directory, "snapshot", "notes.txt"), "unknown"));
        nested.RequireRetained(Path.Combine("snapshot", "notes.txt"));

        var folder = new Fixture(root, "unknown-empty-directory");
        folder.FailJobAfter(directory => Directory.CreateDirectory(Path.Combine(directory, "snapshot", "other")));
        folder.RequireRetained();

        var altered = new Fixture(root, "altered-snapshot-file");
        altered.FailJobAfter(directory => File.WriteAllText(Path.Combine(directory, "snapshot", "sq.version"), "altered"));
        altered.RequireRetained();

        // An open handle refuses exclusive access just as a running image does.
        var open = new Fixture(root, "open-file");
        FileStream? handle = null;
        try
        {
            open.FailJobAfter(directory => handle = new FileStream(
                Path.Combine(directory, "snapshot", "sq.version"), FileMode.Open, FileAccess.Read, FileShare.Read));
            open.RequireRetained();
        }
        finally { handle?.Dispose(); }

        var redirected = new Fixture(root, "redirected");
        var outside = Directory.CreateDirectory(Path.Combine(root, "outside")).FullName;
        var sentinel = Path.Combine(outside, "sentinel.txt");
        File.WriteAllText(sentinel, "outside");
        var linked = true;
        string? link = null;
        redirected.FailJobAfter(directory =>
        {
            link = Path.Combine(directory, "snapshot", "linked");
            try { Directory.CreateSymbolicLink(link, outside); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { linked = false; }
        });
        if (linked)
        {
            redirected.RequireRetained();
            Directory.Delete(link!); // Removes only the link, before the shared cleanup.
        }
        else Console.WriteLine("SKIP: this host cannot create symbolic links; the redirected preparation case did not run.");
        Require(File.ReadAllText(sentinel) == "outside", "Cleanup followed a redirected directory.");
    }

    private static void KeepsUncertainAndVerifiedHandoffs(string root)
    {
        var uncertain = new Fixture(root, "start-uncertain");
        uncertain.ExpectFailure<IOException>(startHelper: (_, _) => throw new IOException("synthetic uncertain start"));
        uncertain.RequireRetained("job.json");

        // An unassociated Process fails the readiness wait after the start has returned.
        var lost = new Fixture(root, "helper-lost");
        lost.ExpectFailure<InvalidOperationException>(startHelper: (_, _) => new Process());
        lost.RequireRetained("job.json");

        var verified = new Fixture(root, "verified");
        verified.Prepare(File.WriteAllText, (_, job) =>
        {
            // Written before returning, so the wait succeeds at once and never reaches Kill.
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(job)!, "ready"), "0");
            return Process.GetCurrentProcess();
        });
        verified.RequireRetained("job.json", "ready");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class Fixture
    {
        private readonly string _name;
        private readonly string _recovery;
        private readonly string _earlier;
        private readonly long _packageSize;
        private readonly string _packageSha256;
        private Dictionary<string, string> _installed = [];

        internal string Installation { get; }
        internal string Package { get; }

        internal Fixture(string root, string name, string packageEntry = "lib/app/CycleArc.exe")
        {
            _name = name;
            var directory = Path.Combine(root, name);
            Installation = Path.Combine(directory, "installation");
            _recovery = Path.Combine(directory, "recovery");
            var current = Directory.CreateDirectory(Path.Combine(Installation, "current")).FullName;
            Directory.CreateDirectory(Path.Combine(current, "assets"));
            File.WriteAllText(Path.Combine(current, "CycleArc.exe"), "synthetic previous desktop");
            File.WriteAllText(Path.Combine(current, "sq.version"), "1.0.0");
            File.WriteAllText(Path.Combine(current, "assets", "data.txt"), "synthetic asset");
            File.WriteAllText(Path.Combine(Installation, "Update.exe"), "synthetic updater");
            File.WriteAllText(Path.Combine(Installation, "CycleArc.exe"), "synthetic launcher");

            Package = Path.Combine(Directory.CreateDirectory(Path.Combine(Installation, "packages")).FullName, PackageName);
            using (var zip = ZipFile.Open(Package, ZipArchiveMode.Create))
            using (var writer = new StreamWriter(zip.CreateEntry(packageEntry).Open()))
                writer.Write("synthetic next desktop");
            var bytes = File.ReadAllBytes(Package);
            _packageSize = bytes.Length;
            _packageSha256 = Convert.ToHexString(SHA256.HashData(bytes));

            // An earlier update that still needs its copy must survive every later preparation.
            _earlier = Path.Combine(_recovery, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(_earlier, "snapshot"));
            File.WriteAllText(Path.Combine(_earlier, "snapshot", "CycleArc.exe"), "earlier copy");
            File.WriteAllText(Path.Combine(_earlier, "failed"), "recovery-required");
        }

        internal void Prepare(Action<string, string> writeJob, Func<string, string, Process> startHelper,
            Action<TimeSpan>? retryDelay = null)
        {
            _installed = ReadTree(Installation);
            ManagedUpdateSupervisor.PrepareHandoff(_recovery, Installation, PackageName, _packageSize,
                _packageSha256, "9.9.9", "1.0.0", writeJob, startHelper, retryDelay);
        }

        internal void ExpectFailure<T>(Action<string, string>? writeJob = null,
            Func<string, string, Process>? startHelper = null, Action<TimeSpan>? retryDelay = null) where T : Exception
        {
            var startCalled = false;
            try
            {
                Prepare(writeJob ?? File.WriteAllText, (helper, job) =>
                {
                    startCalled = true;
                    return startHelper is null
                        ? throw new InvalidOperationException("The helper start was reached.")
                        : startHelper(helper, job);
                }, retryDelay);
            }
            catch (Exception ex)
            {
                Require(ex.GetType() == typeof(T), $"{_name}: expected {typeof(T).Name}, received {ex}");
                Require(startCalled == (startHelper is not null), $"{_name}: the helper start did not match the failed step.");
                return;
            }
            throw new InvalidOperationException($"{_name}: the preparation unexpectedly succeeded.");
        }

        internal void FailJobAfter(Action<string> tamper) => ExpectFailure<IOException>(writeJob: (path, _) =>
        {
            tamper(Path.GetDirectoryName(path)!);
            throw new IOException("synthetic job failure");
        });

        internal void RequireDiscarded()
        {
            Require(Preparations().Length == 0, $"{_name}: an abandoned preparation was left behind.");
            RequireUntouched();
        }

        internal void RequireRetained(params string[] expected)
        {
            Require(Preparations() is [var directory]
                && new[] { "CycleArc.exe", "sq.version", Path.Combine("assets", "data.txt"),
                        Path.Combine(".root", "Squirrel.exe"), Path.Combine(".root", "CycleArc_ExecutionStub.exe") }
                    .All(file => File.Exists(Path.Combine(directory, "snapshot", file)))
                && expected.All(file => File.Exists(Path.Combine(directory, file))),
                $"{_name}: a preparation that must be kept was removed or partly deleted.");
            RequireUntouched();
        }

        private string[] Preparations() => Directory.GetDirectories(_recovery)
            .Where(path => !path.Equals(_earlier, StringComparison.OrdinalIgnoreCase)).ToArray();

        private void RequireUntouched()
        {
            Require(File.ReadAllText(Path.Combine(_earlier, "snapshot", "CycleArc.exe")) == "earlier copy"
                && File.Exists(Path.Combine(_earlier, "failed")), $"{_name}: an earlier recovery copy changed.");
            var installed = ReadTree(Installation);
            Require(installed.Count == _installed.Count
                && installed.All(file => _installed.TryGetValue(file.Key, out var hash) && hash == file.Value),
                $"{_name}: the installation changed.");
        }

        private static Dictionary<string, string> ReadTree(string root) =>
            Directory.GetFiles(root, "*", SearchOption.AllDirectories).ToDictionary(
                path => Path.GetRelativePath(root, path),
                path => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))));
    }
}
