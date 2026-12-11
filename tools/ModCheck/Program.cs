namespace ModCheck;

internal static class Program
{
    private static int Main(string[] args)
    {
        return ModCheckRunner.Run(args, Console.Out);
    }
}
