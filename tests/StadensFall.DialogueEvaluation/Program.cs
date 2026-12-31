using System.Text;
using StadensFall.DialogueEvaluation;

// The separate real-model evaluation harness (task 3.4). Not part of the fast run. See docs/evaluation/dialogue-corpus-v0.md section 8.5 and docs/development-setup.md.
Console.OutputEncoding = new UTF8Encoding(false);
using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};
return await Cli.RunAsync(args, Console.Out, Console.Error, cancellation.Token);
