using System.Diagnostics;

namespace ChocolateRoboticsExpansion.Tests;

/// <summary>
/// <c>tools/Import-Armour.ps1</c> (docs/armour.md) with a stand-in for Blender, a PowerShell script that records its arguments and writes the item's
/// files when told to, and a stand-in Blendshi checkout: the command it runs, the files it checks for, and how it keeps the Blendshi clone current.
/// Skipped where PowerShell 7 (<c>pwsh</c>) is not on the path.
/// </summary>
public sealed class ImportArmourTests : IDisposable
{
    /// <summary>
    /// The scratch folder of one test.
    /// </summary>
    readonly string _root = Path.Combine(Path.GetTempPath(), "ImportArmourTests-" + Guid.NewGuid().ToString("N"));

    /// <summary>
    /// Makes the scratch folder with a rig file and the stand-in Blender.
    /// </summary>
    public ImportArmourTests()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(Rig, "");
        File.WriteAllText(Blender, """
            $i = [array]::IndexOf($args, '--')
            "blender got: $($args -join ' | ')"
            if ($env:FAKE_WRITE -eq '1') {
                foreach ($kind in 'male.mesh', 'female.mesh', 'd.dds', 'n.dds') { Set-Content (Join-Path $args[$i + 1] "$($args[$i + 2])_$kind") 'x' }
            }
            exit [int]$env:FAKE_EXIT
            """);
    }

    /// <summary>
    /// Deletes the scratch folder.
    /// </summary>
    public void Dispose()
    {
        foreach (string file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories)) File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void A_dry_run_prints_Blenders_command_with_the_pieces_and_the_glow()
    {
        string blendshi = StandInBlendshi();

        var (code, output) = Run(env: null, "-Blend", Rig, "-Item", "mymod_plate_helm", "-Out", Out, "-Blendshi", blendshi, "-NoUpdate",
            "-Blender", Blender, "-Pieces", "helm,visor", "-Glow", "lenses", "-Size", "1024", "-DryRun");

        Assert.True(code == 0, output);
        string script = Path.Combine(blendshi, "scripts", "to_kenshi.py");
        Assert.Contains($"-b {Rig} --python-exit-code 1 --python {script} -- {Out} mymod_plate_helm --size 1024 --pieces helm,visor --glow lenses --glow-alpha 170", output);
    }

    [Fact]
    public void The_item_files_Blender_writes_are_listed()
    {
        var (code, output) = Run(new() { ["FAKE_WRITE"] = "1", ["FAKE_EXIT"] = "0" },
            "-Blend", Rig, "-Item", "mymod_helm", "-Out", Out, "-Blendshi", StandInBlendshi(), "-NoUpdate", "-Blender", Blender);

        Assert.True(code == 0, output);
        foreach (string kind in new[] { "male.mesh", "female.mesh", "d.dds", "n.dds" })
            Assert.Contains("Wrote " + Path.Combine(Out, "mymod_helm_" + kind), output);
    }

    [Fact]
    public void Blender_writing_nothing_fails()
    {
        var (code, output) = Run(new() { ["FAKE_WRITE"] = "0", ["FAKE_EXIT"] = "0" },
            "-Blend", Rig, "-Item", "mymod_helm", "-Out", Out, "-Blendshi", StandInBlendshi(), "-NoUpdate", "-Blender", Blender);

        Assert.NotEqual(0, code);
        Assert.Contains("Blender wrote no mymod_helm_male.mesh", output);
    }

    [Fact]
    public void Blender_failing_fails()
    {
        var (code, output) = Run(new() { ["FAKE_WRITE"] = "1", ["FAKE_EXIT"] = "3" },
            "-Blend", Rig, "-Item", "mymod_helm", "-Out", Out, "-Blendshi", StandInBlendshi(), "-NoUpdate", "-Blender", Blender);

        Assert.NotEqual(0, code);
        Assert.Contains("Blender failed (exit 3)", output);
    }

    [Fact]
    public void An_item_name_with_other_characters_is_refused()
    {
        var (code, output) = Run(env: null, "-Blend", Rig, "-Item", "my-helm", "-Out", Out, "-Blendshi", StandInBlendshi(), "-NoUpdate",
            "-Blender", Blender, "-DryRun");

        Assert.NotEqual(0, code);
        Assert.Contains("letters, digits and underscores only", output);
    }

    [Fact]
    public void A_checkout_without_the_headless_export_is_refused()
    {
        string old = Path.Combine(_root, "old-blendshi");
        Directory.CreateDirectory(old);

        var (code, output) = Run(env: null, "-Blend", Rig, "-Item", "mymod_helm", "-Out", Out, "-Blendshi", old, "-NoUpdate", "-Blender", Blender,
            "-DryRun");

        Assert.NotEqual(0, code);
        Assert.Contains("No scripts\\to_kenshi.py", output);
    }

    [Fact]
    public void The_clone_is_pulled_to_the_branchs_newest_commit()
    {
        string remote = Remote();
        string clone = Path.Combine(_root, "clone");
        Git(_root, "clone", "-q", "-b", "beta", remote, clone);
        File.WriteAllText(Path.Combine(remote, "scripts", "to_kenshi.py"), "newest");
        Git(remote, "commit", "-qam", "newer");

        var (code, output) = Run(env: null, "-Blend", Rig, "-Item", "mymod_helm", "-Out", Out, "-Blendshi", clone, "-Blender", Blender, "-DryRun");

        Assert.True(code == 0, output);
        Assert.Equal("newest", File.ReadAllText(Path.Combine(clone, "scripts", "to_kenshi.py")));
    }

    [Fact]
    public void A_clone_with_local_changes_is_used_as_it_is()
    {
        string remote = Remote();
        string clone = Path.Combine(_root, "clone");
        Git(_root, "clone", "-q", "-b", "beta", remote, clone);
        File.WriteAllText(Path.Combine(remote, "scripts", "to_kenshi.py"), "newest");
        Git(remote, "commit", "-qam", "newer");
        File.WriteAllText(Path.Combine(clone, "scripts", "to_kenshi.py"), "mine");

        var (code, output) = Run(env: null, "-Blend", Rig, "-Item", "mymod_helm", "-Out", Out, "-Blendshi", clone, "-Blender", Blender, "-DryRun");

        Assert.True(code == 0, output);
        Assert.Contains("has local changes", output);
        Assert.Equal("mine", File.ReadAllText(Path.Combine(clone, "scripts", "to_kenshi.py")));
    }

    /// <summary>
    /// The scratch rig file.
    /// </summary>
    string Rig => Path.Combine(_root, "rig.blend");

    /// <summary>
    /// The stand-in Blender.
    /// </summary>
    string Blender => Path.Combine(_root, "blender.ps1");

    /// <summary>
    /// The folder the item's files go into.
    /// </summary>
    string Out => Path.Combine(_root, "items");

    /// <summary>
    /// A folder laid out as a Blendshi checkout, with an empty <c>scripts/to_kenshi.py</c>.
    /// </summary>
    string StandInBlendshi()
    {
        string dir = Path.Combine(_root, "blendshi");
        Directory.CreateDirectory(Path.Combine(dir, "scripts"));
        File.WriteAllText(Path.Combine(dir, "scripts", "to_kenshi.py"), "");
        return dir;
    }

    /// <summary>
    /// A git repo with a <c>beta</c> branch holding <c>scripts/to_kenshi.py</c>, standing in for Blendshi on GitHub.
    /// </summary>
    string Remote()
    {
        string remote = Path.Combine(_root, "remote");
        Directory.CreateDirectory(Path.Combine(remote, "scripts"));
        Git(remote, "init", "-q", "-b", "beta");
        Git(remote, "config", "user.email", "tests@example.com");
        Git(remote, "config", "user.name", "Tests");
        File.WriteAllText(Path.Combine(remote, "scripts", "to_kenshi.py"), "first");
        Git(remote, "add", ".");
        Git(remote, "commit", "-qm", "first");
        return remote;
    }

    /// <summary>
    /// Runs git in <paramref name="dir"/> and fails the test when it fails.
    /// </summary>
    static void Git(string dir, params string[] args)
    {
        var (code, output) = Start("git", dir, env: null, args);
        Assert.True(code == 0, $"git {string.Join(' ', args)}: {output}");
    }

    /// <summary>
    /// Runs the script with <paramref name="args"/> in PowerShell 7 and the extra environment <paramref name="env"/>; the exit code and all its output.
    /// </summary>
    static (int Code, string Output) Run(Dictionary<string, string>? env, params string[] args)
    {
        string? pwsh = Pwsh();
        Assert.SkipWhen(pwsh is null, "PowerShell 7 (pwsh) is not on the path");

        string script = Path.Combine(RepoRoot(), "tools", "Import-Armour.ps1");
        return Start(pwsh!, RepoRoot(), env, ["-NoProfile", "-NonInteractive", "-File", script, .. args]);
    }

    /// <summary>
    /// Runs <paramref name="file"/> in <paramref name="dir"/>; its exit code and output.
    /// </summary>
    static (int Code, string Output) Start(string file, string dir, Dictionary<string, string>? env, IEnumerable<string> args)
    {
        var start = new ProcessStartInfo(file) { RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = dir };
        foreach (string arg in args) start.ArgumentList.Add(arg);
        foreach (var (name, value) in env ?? []) start.Environment[name] = value;
        start.Environment["NO_COLOR"] = "1";

        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEndAsync();
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output + error.Result);
    }

    /// <summary>
    /// The path of <c>pwsh</c> on the path; null without one.
    /// </summary>
    static string? Pwsh()
    {
        string name = OperatingSystem.IsWindows() ? "pwsh.exe" : "pwsh";
        return (Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(dir => Path.Combine(dir, name))
            .FirstOrDefault(File.Exists);
    }

    /// <summary>
    /// The repo's root (the folder holding tools/Import-Armour.ps1), found walking up from the test's output folder.
    /// </summary>
    static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "tools", "Import-Armour.ps1"))) return dir.FullName;

        throw new DirectoryNotFoundException("No tools/Import-Armour.ps1 above " + AppContext.BaseDirectory);
    }
}
