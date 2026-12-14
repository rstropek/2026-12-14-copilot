// Quality gate, for humans and agents: format, build, tests, lint, e2e.
//
//   dotnet run qa.cs              everything
//   dotnet run qa.cs -- --no-e2e  without the browser tests
//
// Prints the output of a step only if it fails. Exit code 0 = green.

using System.Diagnostics;

string root = Directory.GetCurrentDirectory();
string web = Path.Combine(root, "SolarWeb");
if (!File.Exists(Path.Combine(root, "SolarPlanner.slnx")))
{
    Console.Error.WriteLine("Run this from the repository root.");
    return 1;
}

(string Name, string Folder, string Command)[] steps =
[
    ("API format", root, "dotnet format SolarPlanner.slnx --verify-no-changes"),
    ("API build", root, "dotnet build SolarPlanner.slnx --nologo"),
    ("API tests", root, "dotnet test --solution SolarPlanner.slnx --no-build"),
    ("Web lint", web, "npm run lint"),
    ("Web build", web, "npm run build"),
    ("Web tests", web, "npm test"),
    ("E2E tests", web, "npm run e2e"),
];

bool green = true;
foreach ((string name, string folder, string command) in steps)
{
    if (name == "E2E tests" && args.Contains("--no-e2e"))
    {
        continue;
    }

    Stopwatch watch = Stopwatch.StartNew();
    (int exitCode, string output) = await RunAsync(command, folder);
    Console.WriteLine($"{(exitCode == 0 ? "PASS" : "FAIL")}  {name,-10} {watch.Elapsed.TotalSeconds,5:0.0}s  {command}");
    if (exitCode != 0)
    {
        green = false;
        Console.WriteLine(output);
    }
}

Console.WriteLine(green ? "QA GREEN" : "QA RED");
return green ? 0 : 1;

static async Task<(int ExitCode, string Output)> RunAsync(string command, string folder)
{
    // npm is a script on Windows → always go through a shell
    ProcessStartInfo start = OperatingSystem.IsWindows()
        ? new("cmd.exe", ["/c", command])
        : new("/bin/sh", ["-c", command]);
    start.WorkingDirectory = folder;
    start.RedirectStandardOutput = true;
    start.RedirectStandardError = true;

    using Process process = Process.Start(start) ?? throw new InvalidOperationException($"Cannot start: {command}");
    Task<string> output = process.StandardOutput.ReadToEndAsync();
    Task<string> errors = process.StandardError.ReadToEndAsync();
    await process.WaitForExitAsync();
    return (process.ExitCode, await output + await errors);
}
