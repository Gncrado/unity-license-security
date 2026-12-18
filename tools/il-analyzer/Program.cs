using Mono.Cecil;

if (args is ["benchmark", var root])
{
    Environment.ExitCode = Benchmark.Run(root);
    return;
}

if (args.Length != 2 || args[0] != "inspect")
{
    Console.WriteLine("Usage: IlAnalyzer benchmark <assemblies-directory>");
    Environment.ExitCode = 2;
    Console.WriteLine("Usage: IlAnalyzer inspect <assembly-path>");
    return;
}

string path = args[1];

if (!File.Exists(path))
{
    Console.WriteLine("File not found.");
    return;
}

try
{
    using var assembly = AssemblyDefinition.ReadAssembly(path);

    var module = assembly.MainModule;

    var types = module.GetTypes()
        .Where(t => t.Name != "<Module>")
        .ToList();

    int methodCount = types.Sum(t => t.Methods.Count);

    Console.WriteLine("=== ASSEMBLY INFORMATION ===");
    Console.WriteLine($"Assembly: {assembly.Name.Name}");
    Console.WriteLine($"Version: {assembly.Name.Version}");
    Console.WriteLine($"Module: {module.Name}");
    Console.WriteLine($"Types: {types.Count}");
    Console.WriteLine($"Methods: {methodCount}");

    Console.WriteLine("\n=== REFERENCES ===");

    foreach (var reference in module.AssemblyReferences)
    {
        Console.WriteLine(reference.Name);
    }
}
catch (Exception ex)
{
    Console.WriteLine($"Error: {ex.Message}");
}