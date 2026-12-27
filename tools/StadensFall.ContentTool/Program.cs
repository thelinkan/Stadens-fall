namespace StadensFall.ContentTool;

internal static class Program
{
    private static int Main(string[] args) => ContentToolCli.Run(args, Console.Out, Console.Error);
}
