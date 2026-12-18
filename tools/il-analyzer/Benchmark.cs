using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;

internal static class Benchmark
{
    private static readonly string[] Variants =
        ["plain", "renamed", "strings-constants", "control-flow", "proxy-decoys", "full"];

    public static int Run(string root)
    {
        var rows = new List<string>
        {
            "variant,bytes,string_heap,user_string_heap,guid_heap,blob_heap,types,methods,sha256"
        };
        string current = root;
        try
        {
            var report = new List<string>
            {
                "# Altı sürümün yapısal karşılaştırması",
                "",
                "| Varyant | KiB | Tip | Metot | switch | ldstr |",
                "|---|---:|---:|---:|---:|---:|"
            };
            var metrics = new List<string> { "variant,bytes,types,methods,switch_count,ldstr_count" };
            foreach (var variant in Variants)
            {
                current = Path.Combine(root, variant, "Assembly-CSharp.dll");
                if (!File.Exists(current))
                {
                    var build = Path.Combine(root, variant, "SlappyBird_Data", "Managed", "Assembly-CSharp.dll");
                    if (File.Exists(build)) current = build;
                }
                var bytes = File.ReadAllBytes(current);
                using var stream = new MemoryStream(bytes, writable: false);
                using var pe = new PEReader(stream);
                var reader = pe.GetMetadataReader();
                var metadata = pe.GetMetadata();
                int Count(HeapIndex heap)
                {
                    var data = metadata.GetReader(reader.GetHeapMetadataOffset(heap),
                                                  reader.GetHeapSize(heap));
                    if (heap == HeapIndex.Guid)
                        return data.Length / 16;

                    int count = 0;
                    if (heap == HeapIndex.String)
                    {
                        // Count the reserved empty string, excluding alignment padding.
                        while (data.RemainingBytes > 0)
                        {
                            string name = data.ReadUTF8(data.IndexOf(0));
                            data.ReadByte();
                            if (count == 0 || name.Length > 0) count++;
                        }
                        return count;
                    }

                    // Match ILSpy's heap view, including zero-length records.
                    while (data.RemainingBytes > 0)
                    {
                        int length = data.ReadCompressedInteger();
                        data.Offset += length;
                        count++;
                    }
                    return count;
                }

                int types = reader.TypeDefinitions.Count(h =>
                    !reader.StringComparer.Equals(reader.GetTypeDefinition(h).Name, "<Module>"));
                // Aggregate only. Do not export individual methods or literal values.
                using var module = Mono.Cecil.ModuleDefinition.ReadModule(new MemoryStream(bytes, false));
                int switches = 0, strings = 0;
                foreach (var method in module.GetTypes().SelectMany(t => t.Methods))
                {
                    if (!method.HasBody) continue;
                    foreach (var instruction in method.Body.Instructions)
                    {
                        if (instruction.OpCode.Code == Mono.Cecil.Cil.Code.Switch) switches++;
                        if (instruction.OpCode.Code == Mono.Cecil.Cil.Code.Ldstr) strings++;
                    }
                }
                int methods = reader.MethodDefinitions.Count;
                metrics.Add($"{variant},{bytes.Length},{types},{methods},{switches},{strings}");
                report.Add(FormattableString.Invariant(
                    $"| {variant} | {bytes.Length / 1024.0:0.##} | {types} | {methods} | {switches} | {strings} |"));
                rows.Add(string.Join(",", variant, bytes.Length, Count(HeapIndex.String),
                    Count(HeapIndex.UserString), Count(HeapIndex.Guid), Count(HeapIndex.Blob),
                    types, reader.MethodDefinitions.Count, Convert.ToHexStringLower(SHA256.HashData(bytes))));
            }

            report.AddRange([
                "",
                "Tip sayısı iç tipleri içerir. <Module> sayılmaz. Her switch komutu bir kez sayılır.",
                "ldstr sütunu IL içindeki metin yükleme komutlarını sayar. Aynı metin birden çok kez yüklenebilir.",
                "Bu sayılar çalışma sıklığını veya güvenlik düzeyini ölçmez.",
                "",
                "Kapsam dışında kalan ölçümler: lisans tespit stratejileri, yama sonuçları ve manuel süreler."
            ]);
            current = Path.GetFullPath("experiments/attack");
            Directory.CreateDirectory(current);
            WriteReport(Path.Combine(current, "automated_benchmark.csv"), metrics);
            WriteReport(Path.Combine(current, "automated_benchmark.md"), report);
            WriteReport(Path.GetFullPath("assembly_metrics.csv"), rows);
            foreach (var row in report) Console.WriteLine(row);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"{current}: {ex.Message}");
            return 1;
        }
    }

    private static void WriteReport(string current, List<string> rows)
    {
        string temp = current + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllLines(temp, rows);
            File.Move(temp, current, overwrite: true);
        }
        finally
        {
            File.Delete(temp);
        }
        Console.WriteLine($"Saved: {current}");
    }
}
