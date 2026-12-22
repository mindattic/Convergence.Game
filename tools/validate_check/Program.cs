using System;
using System.IO;
using Convergence.Core.Content;

/// <summary>GG-T2797: loads the shipped content as the game does and prints every ContentLoader.Validate problem, exit 1 when
/// there is any. No game and no tests; run from the repo root: dotnet run --project tools/validate_check</summary>
static class Program
{
    static int Main(string[] args)
    {
        string content = Path.Combine(args.Length > 0 ? args[0] : Directory.GetCurrentDirectory(), "Assets", "Convergence", "Resources", "Content");
        var db = ContentLoader.Load(name =>
        {
            var file = Path.Combine(content, name + ".json");
            return File.Exists(file) ? File.ReadAllText(file) : null;
        });
        var problems = ContentLoader.Validate(db);
        foreach (var p in problems) Console.WriteLine(p);
        Console.WriteLine(problems.Count + " problem(s)");
        return problems.Count == 0 ? 0 : 1;
    }
}
