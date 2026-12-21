using StadensFall.Traceability;

// Traceability validator (task 1.10).
// Usage: dotnet run --project tools/StadensFall.Traceability -- [--repo <root>] [--tasks <file>] [--roadmap <file>] [--tracker <file>]
// Exit code 0: no findings. 1: findings. 2: usage or I/O error.
return Cli.Run(args, Console.Out, Console.Error);

