using Mono.Cecil;
using Mono.Cecil.Cil;

if (args is ["il-stats" or "call-stats", var directory])
{
    Environment.ExitCode = PrintStats(directory, callsOnly: args[0] == "call-stats");
    return;
}

if (args is ["strings", var input])
{
    Environment.ExitCode = PrintStringStats(input);
    return;
}

if (args is ["benchmark", var root])
{
    Environment.ExitCode = Benchmark.Run(root);
    return;
}

if (args.Length != 2 || args[0] != "inspect")
{
    Console.WriteLine("Usage: IlAnalyzer benchmark <assemblies-directory>");
    Console.WriteLine("Usage: IlAnalyzer strings <assembly-path>");
    Console.WriteLine("Usage: IlAnalyzer il-stats <assemblies-directory>");
    Console.WriteLine("Usage: IlAnalyzer call-stats <assemblies-directory>");
    Environment.ExitCode = 2;
    Console.WriteLine("Usage: IlAnalyzer inspect <assembly-path>");
    return;
}

string path = args[1];

if (!File.Exists(path))
{
    Console.Error.WriteLine("File not found.");
    Environment.ExitCode = 1;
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

    Console.WriteLine($"Bytes: {new FileInfo(path).Length}");
    Console.WriteLine($"Fields: {types.Sum(t => t.Fields.Count)}");

    long literals = 0, integers = 0, switches = 0, calls = 0, virtualCalls = 0;
    foreach (var method in types.SelectMany(t => t.Methods))
    {
        if (!method.HasBody) continue;
        foreach (var instruction in method.Body.Instructions)
        {
            switch (instruction.OpCode.Code)
            {
                case Code.Ldstr: literals++; break;
                case Code.Ldc_I4 or Code.Ldc_I4_S or Code.Ldc_I4_M1
                    or Code.Ldc_I4_0 or Code.Ldc_I4_1 or Code.Ldc_I4_2
                    or Code.Ldc_I4_3 or Code.Ldc_I4_4 or Code.Ldc_I4_5
                    or Code.Ldc_I4_6 or Code.Ldc_I4_7 or Code.Ldc_I4_8:
                    integers++;
                    break;
                case Code.Switch: switches++; break;
                case Code.Call: calls++; break;
                case Code.Callvirt: virtualCalls++; break;
            }
        }
    }
    Console.WriteLine($"ldstr: {literals}");
    Console.WriteLine($"ldc.i4: {integers}");
    Console.WriteLine($"switch: {switches}");
    Console.WriteLine($"call: {calls}");
    Console.WriteLine($"callvirt: {virtualCalls}");

    // Follow local base classes without loading or running Unity assemblies.
    var localTypes = types.ToDictionary(t => t.FullName, StringComparer.Ordinal);
    bool IsBehaviour(TypeDefinition type)
    {
        var visited = new HashSet<string>();
        var parent = type.BaseType;
        while (parent != null)
        {
            var name = parent.GetElementType().FullName;
            if (name == "UnityEngine.MonoBehaviour") return true;
            if (parent.Scope != module || !visited.Add(name)
                || !localTypes.TryGetValue(name, out var next)) break;
            parent = next.BaseType;
        }
        return false;
    }

    string[] callbacks = [
        "Awake", "OnEnable", "Start", "FixedUpdate", "Update", "LateUpdate",
        "OnGUI", "OnApplicationFocus", "OnApplicationPause", "OnApplicationQuit",
        "OnDisable", "OnDestroy", "Reset", "OnValidate", "OnDrawGizmos",
        "OnDrawGizmosSelected", "OnBeforeTransformParentChanged", "OnTransformParentChanged",
        "OnTransformChildrenChanged", "OnBecameVisible", "OnBecameInvisible",
        "OnPreCull", "OnPreRender", "OnPostRender", "OnRenderObject", "OnWillRenderObject"
    ];
    Console.WriteLine("\n=== MONOBEHAVIOUR / DECLARED CALLBACKS ===");
    var behaviours = types.Where(IsBehaviour).ToList();
    Console.WriteLine($"MonoBehaviours: {behaviours.Count}");
    foreach (var type in behaviours)
    {
        var names = callbacks.Where(name => type.Methods.Any(m =>
            !m.IsStatic && m.Name == name && !m.HasGenericParameters &&
            (m.ReturnType.FullName == "System.Void" ||
             (name == "Start" && m.ReturnType.FullName == "System.Collections.IEnumerator")) &&
            (name is "OnApplicationFocus" or "OnApplicationPause"
                ? m.Parameters.Count == 1 && m.Parameters[0].ParameterType.FullName == "System.Boolean"
                : m.Parameters.Count == 0)));
        Console.WriteLine($"{type.FullName}: {string.Join(", ", names.DefaultIfEmpty("-"))}");
    }

    Console.WriteLine("\n=== REFERENCES ===");

    foreach (var reference in module.AssemblyReferences)
    {
        Console.WriteLine(reference.Name);
    }
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Error: {ex.Message}");
    Environment.ExitCode = 1;
}

// Static ldstr sites only. Never print the operands or execute the assembly.
static int PrintStringStats(string inputPath)
{
    try
    {
        using var module = ModuleDefinition.ReadModule(inputPath);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        int loads = 0, longest = 0;
        long totalLength = 0;
        foreach (var method in module.GetTypes().SelectMany(t => t.Methods))
        {
            if (!method.HasBody) continue;
            foreach (var instruction in method.Body.Instructions)
            {
                if (instruction.OpCode.Code != Mono.Cecil.Cil.Code.Ldstr) continue;
                string value = (string)instruction.Operand;
                counts[value] = counts.GetValueOrDefault(value) + 1;
                loads++;
                totalLength += value.Length;
                longest = Math.Max(longest, value.Length);
            }
        }

        double average = loads == 0 ? 0 : (double)totalLength / loads;
        Console.WriteLine("loads,unique,mean_utf16,max_utf16,repeated_unique");
        Console.WriteLine(FormattableString.Invariant(
            $"{loads},{counts.Count},{average:F2},{longest},{counts.Values.Count(n => n > 1)}"));
        return 0;
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Cannot read assembly: {ex.GetType().Name}");
        return 1;
    }
}

// Aggregate static instruction counts. A switch counts once, regardless of its targets.
static int PrintStats(string directory, bool callsOnly)
{
    string[] variants = ["plain", "renamed", "strings-constants", "control-flow", "proxy-decoys", "full"];
    var lines = new List<string>
    {
        callsOnly ? "variant,call,callvirt,calli,total_calls,newobj"
                  : "variant,instructions,conditional_without_switch,unconditional,switch,ldstr"
    };
    foreach (string variant in variants)
    {
        try
        {
            string file = Path.Combine(directory, variant, "Assembly-CSharp.dll");
            if (!File.Exists(file))
                file = Path.Combine(directory, variant, "SlappyBird_Data", "Managed", "Assembly-CSharp.dll");
            using var module = ModuleDefinition.ReadModule(file);
            long calls = 0, virtualCalls = 0, indirect = 0, constructors = 0;
            long total = 0, conditional = 0, unconditional = 0, switches = 0, strings = 0;
            foreach (var method in module.GetTypes().SelectMany(t => t.Methods))
            {
                if (!method.HasBody) continue;
                foreach (var instruction in method.Body.Instructions)
                {
                    total++;
                    var op = instruction.OpCode;
                    if (callsOnly)
                    {
                        // Count encoded sites, not runtime invocations. Keep newobj separate.
                        switch (op.Code)
                        {
                            case Code.Call: calls++; break;
                            case Code.Callvirt: virtualCalls++; break;
                            case Code.Calli: indirect++; break;
                            case Code.Newobj: constructors++; break;
                        }
                        continue;
                    }
                    if (op.Code == Code.Switch) switches++;
                    else if (op.FlowControl == FlowControl.Cond_Branch) conditional++;
                    else if (op.FlowControl == FlowControl.Branch) unconditional++;
                    if (op.Code == Code.Ldstr) strings++;
                }
            }
            lines.Add(callsOnly
                ? $"{variant},{calls},{virtualCalls},{indirect},{calls + virtualCalls + indirect},{constructors}"
                : $"{variant},{total},{conditional},{unconditional},{switches},{strings}");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"{variant}: {ex.Message}");
            return 1;
        }
    }
    foreach (var line in lines) Console.WriteLine(line);
    return 0;
}
