using System.Text;
using StadensFall.SyntheticCase;

// Runs a synthetic investigation from the command line (task 2.31).
//
//   dotnet run --project tests/StadensFall.SyntheticCase -- hamn full          the built-in full script of the definition 'hamn'
//   dotnet run --project tests/StadensFall.SyntheticCase -- skog alternative   the built-in script of the other route of 'skog'
//   dotnet run --project tests/StadensFall.SyntheticCase -- hamn script.txt    a script file (one harness line per line, '#' starts a comment)
//   dotnet run --project tests/StadensFall.SyntheticCase -- skog -              the script from standard input
//
// Exit code 0 when the script ran, 2 for a usage error, 1 when the synthetic content or the script cannot be set up. Output is UTF-8 and deterministic.
const string Usage = "usage: StadensFall.SyntheticCase (hamn|skog) (full|alternative|-|<script-file>)";

if (args.Length != 2)
{
    Console.Error.WriteLine(Usage);
    return 2;
}

var spec = SyntheticSpecs.All.FirstOrDefault(s => s.Name == args[0]);
if (spec is null)
{
    Console.Error.WriteLine(Usage);
    return 2;
}

string script;
switch (args[1])
{
    case "full":
        script = SyntheticScripts.FullInvestigation(spec);
        break;
    case "alternative":
        script = SyntheticScripts.AlternativeRoute(spec);
        break;
    case "-":
        script = Console.In.ReadToEnd();
        break;
    default:
        if (!File.Exists(args[1]))
        {
            Console.Error.WriteLine($"The script file '{args[1]}' does not exist.");
            return 2;
        }

        script = File.ReadAllText(args[1], Encoding.UTF8);
        break;
}

try
{
    Console.OutputEncoding = new UTF8Encoding(false);
    var harness = new TextHarness(SyntheticWorld.Build(spec));
    Console.Out.Write(harness.Run(script));
    return 0;
}
catch (SyntheticCaseException exception)
{
    Console.Error.WriteLine(exception.Message);
    return 1;
}
