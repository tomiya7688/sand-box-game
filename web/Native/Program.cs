using System.Diagnostics;
using SandBox.Web;

// 使い方: dotnet run -c Release --project web/Native -- <mods フォルダ> [radius] [rounds]
var sw = Stopwatch.StartNew();
var scenario = new Scenario(args[0]);
var load = sw.Elapsed.TotalMilliseconds;
int radius = args.Length > 1 ? int.Parse(args[1]) : 3;
int rounds = args.Length > 2 ? int.Parse(args[2]) : 8;
Console.WriteLine($"loadMs={load:F1}");
Console.WriteLine(scenario.Bench(radius, rounds));
