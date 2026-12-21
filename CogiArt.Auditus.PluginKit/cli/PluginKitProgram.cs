// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Auditus.PluginKit.Cli.Commands;

namespace CogiArt.Auditus.PluginKit.Cli;

/// <summary>
/// The entry point of <c>auditus-plugin</c>, the programming environment for CogiArt.Auditus channel plugins. It runs the server's own
/// package reader, sandbox and guarded client; there is no second implementation.
/// </summary>
public static class PluginKitProgram
{
    private const string Usage = """
        auditus-plugin: build and test channel plugins for CogiArt.Auditus

          auditus-plugin new <id>                                  copy the template into a new folder <id>
          auditus-plugin validate <folder|zip>                     check the package with the server's rules, show what it can reach
          auditus-plugin run <folder|zip> --replay <file|folder>   play recordings in the real sandbox, compare the results
          auditus-plugin run <folder|zip> --live check|read|readOne [--set key=value] [--state s] [--since days|time] [--max n] [--id x] [--conversation y]
                                                                   run against the real channel; secrets only from AUDITUS_PLUGIN_SECRET_<KEY> or a prompt
          auditus-plugin pack [folder] [--out folder]              build with npm, write <id>-<version>.zip (reproducible)
          auditus-plugin sign <zip> --key <pem file> [--out file]  add a publisher signature

        Exit codes: 0 ok, 1 differences found, 2 wrong usage, 3 package refused, 4 build failed, 5 live run failed,
                    6 file or folder problem, 7 secret problem, 8 unexpected error.
        """;

    public static async Task<int> Main(string[] args)
    {
        var console = CliConsole.System();
        using var cancellation = new CancellationTokenSource();
        Console.CancelKeyPress += (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            cancellation.Cancel();
        };
        return await RunAsync(args, console, cancellation.Token);
    }

    /// <summary>
    /// Runs one command line and returns its exit code; every error ends as a plain message, never a stack trace.
    /// </summary>
    /// <param name="args">The command line</param>
    /// <param name="console">Where the output goes</param>
    /// <param name="cancellationToken">Cancels the command</param>
    public static async Task<int> RunAsync(IReadOnlyList<string> args, CliConsole console, CancellationToken cancellationToken)
    {
        try
        {
            var arguments = ArgumentParser.Parse(args);
            if (arguments.Has(ArgumentParser.HelpOption))
            {
                console.Out.WriteLine(Usage);
                return ExitCodes.Ok;
            }

            ICliCommand[] commands = [new NewCommand(), new ValidateCommand(), new RunCommand(), new PackCommand(), new SignCommand()];
            var command = commands.FirstOrDefault(candidate => candidate.Name == arguments.Command);
            if (command is null)
            {
                console.Error.WriteLine(Usage);
                return ExitCodes.Usage;
            }

            return await command.RunAsync(arguments, console, cancellationToken);
        }
        catch (CliException exception)
        {
            console.Error.WriteLine(exception.Message);
            return exception.ExitCode;
        }
        catch (OperationCanceledException)
        {
            console.Error.WriteLine("Cancelled.");
            return ExitCodes.Unexpected;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            console.Error.WriteLine("A file could not be read or written: " + exception.GetType().Name);
            return ExitCodes.FileProblem;
        }
        catch (Exception exception)
        {
            console.Error.WriteLine("Unexpected error (" + exception.GetType().Name + "). " + exception.Message);
            return ExitCodes.Unexpected;
        }
    }
}
