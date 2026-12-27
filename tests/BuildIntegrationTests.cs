using System.Diagnostics;
using Xunit;

namespace Trysac.RoslynAsyncAnalyzers.Tests;

/// <summary>Runs a real dotnet build in a temporary folder outside the repository with the built DLL as an Analyzer item.</summary>
public sealed class BuildIntegrationTests
{
    private const string ProjectFile = """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <OutputType>Library</OutputType>
            <TargetFramework>net10.0</TargetFramework>
            <ImplicitUsings>disable</ImplicitUsings>
            <Nullable>disable</Nullable>
          </PropertyGroup>
          <ItemGroup>
            <Analyzer Include="analyzers/Trysac.RoslynAsyncAnalyzers.dll" />
          </ItemGroup>
        </Project>
        """;

    private const string AppSource = """
        using System;
        using System.Threading.Tasks;

        public class Worker
        {
            public async void Save()
            {
                await Task.Delay(1);
            }

            public int Read(Task<int> task)
            {
                return task.Result;
            }

            public async Task<int> Load(Task<int> task)
            {
                return await task;
            }
        }
        """;

    private const string EditorConfig = """
        root = true

        [*.cs]
        dotnet_diagnostic.ASY003.severity = warning
        """;

    [Fact]
    public async Task DotnetBuildReportsTheDefaultRulesFromTheBuiltDll()
    {
        var (exitCode, output) = await BuildAsync(AppSource, null);

        Assert.True(exitCode == 0, output);
        Assert.Contains("warning ASY002", output, StringComparison.Ordinal);
        Assert.Contains("warning ASY001", output, StringComparison.Ordinal);
        Assert.DoesNotContain("ASY003", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnEditorConfigEnablesAsy003()
    {
        var (exitCode, output) = await BuildAsync(AppSource, EditorConfig);

        Assert.True(exitCode == 0, output);
        Assert.Contains("warning ASY003", output, StringComparison.Ordinal);
        Assert.Contains("warning ASY002", output, StringComparison.Ordinal);
    }

    private static async Task<(int ExitCode, string Output)> BuildAsync(string source, string? editorConfig)
    {
        var directory = Directory.CreateTempSubdirectory("asy-integration-");
        try
        {
            var analyzers = directory.CreateSubdirectory("analyzers");
            File.Copy(typeof(AsyncVoidAnalyzer).Assembly.Location, Path.Combine(analyzers.FullName, "Trysac.RoslynAsyncAnalyzers.dll"));
            await File.WriteAllTextAsync(Path.Combine(directory.FullName, "App.csproj"), ProjectFile, CancellationToken.None);
            await File.WriteAllTextAsync(Path.Combine(directory.FullName, "Program.cs"), source, CancellationToken.None);
            if (editorConfig is not null)
            {
                await File.WriteAllTextAsync(Path.Combine(directory.FullName, ".editorconfig"), editorConfig, CancellationToken.None);
            }

            return await RunBuildAsync(directory.FullName);
        }
        finally
        {
            DeleteQuietly(directory);
        }
    }

    private static async Task<(int ExitCode, string Output)> RunBuildAsync(string workingDirectory)
    {
        var startInfo = new ProcessStartInfo(DotnetCommand())
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        startInfo.ArgumentList.Add("build");
        startInfo.ArgumentList.Add("-nologo");
        startInfo.ArgumentList.Add("-nodeReuse:false");
        startInfo.ArgumentList.Add("-p:UseSharedCompilation=false");
        startInfo.ArgumentList.Add("-p:TreatWarningsAsErrors=false");
        startInfo.ArgumentList.Add("-v:minimal");
        PrepareEnvironment(startInfo);

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("The dotnet command did not start.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(4));
        var standardOutput = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var standardError = process.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }

        var output = await standardOutput;
        var errors = await standardError;
        return (process.ExitCode, output + errors);
    }

    private static string DotnetCommand()
    {
        var host = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
        return !string.IsNullOrEmpty(host) && File.Exists(host) ? host : "dotnet";
    }

    private static void PrepareEnvironment(ProcessStartInfo startInfo)
    {
        var environment = startInfo.Environment;
        foreach (var key in environment.Keys.Where(IsInheritedBuildVariable).ToList())
        {
            environment.Remove(key);
        }

        environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        environment["DOTNET_NOLOGO"] = "1";
        environment["DOTNET_SKIP_FIRST_TIME_EXPERIENCE"] = "1";
        environment["DOTNET_CLI_UI_LANGUAGE"] = "en";
        environment["VSLANG"] = "1033";
        environment["PreferredUILang"] = "en-US";
    }

    private static bool IsInheritedBuildVariable(string key)
    {
        return key.StartsWith("MSBUILD", StringComparison.OrdinalIgnoreCase)
            || key.StartsWith("CORECLR_", StringComparison.OrdinalIgnoreCase)
            || key.StartsWith("COR_", StringComparison.OrdinalIgnoreCase);
    }

    private static void DeleteQuietly(DirectoryInfo directory)
    {
        try
        {
            directory.Delete(recursive: true);
        }
        catch (IOException)
        {
            // A leftover temporary folder must not fail the test.
        }
        catch (UnauthorizedAccessException)
        {
            // A leftover temporary folder must not fail the test.
        }
    }
}
