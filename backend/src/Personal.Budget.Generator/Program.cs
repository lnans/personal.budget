using Personal.Budget.Generator.Internal;

if (args.Length < 2)
{
    Console.Error.WriteLine("Usage: Personal.Budget.Generator <assembly.dll> <outputDir>");
    return 1;
}

var assemblyPath = Path.GetFullPath(args[0]);
var outputDir = Path.GetFullPath(args[1]);

// Load the built DLL with its own dependencies (from its .deps.json)
var assembly = new ModelLoadContext(assemblyPath).LoadFromAssemblyPath(assemblyPath);
var generator = new TypeScriptGenerator();
generator.GenerateTypeScriptFile(assembly, outputDir);
return 0;
