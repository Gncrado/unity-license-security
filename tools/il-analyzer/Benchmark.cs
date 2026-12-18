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
            foreach (var variant in Variants)
            {
                current = Path.Combine(root, variant, "Assembly-CSharp.dll");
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
                rows.Add(string.Join(",", variant, bytes.Length, Count(HeapIndex.String),
                    Count(HeapIndex.UserString), Count(HeapIndex.Guid), Count(HeapIndex.Blob),
                    types, reader.MethodDefinitions.Count, Convert.ToHexStringLower(SHA256.HashData(bytes))));
            }

            current = Path.GetFullPath("assembly_metrics.csv");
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
            foreach (var row in rows) Console.WriteLine(row);
            Console.WriteLine($"Saved: {current}");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"{current}: {ex.Message}");
            return 1;
        }
    }
}
