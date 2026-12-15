using System;
using System.Collections.Generic;
using System.Text;

namespace SlappyBird.Editor.Obfuscator.Core
{
    [Serializable]
    public sealed class SymbolMappingEntry
    {
        public string Kind;
        public string Original;
        public string Obfuscated;
    }

    [Serializable]
    public sealed class PassReportEntry
    {
        public string PassId;
        public string DisplayName;
        public int TransformedCount;
        public long ElapsedMs;
        public string Summary;
    }

    [Serializable]
    public sealed class ObfuscationReport
    {
        public string VariantName;
        public string GameMode;
        public string TimestampUtc;
        public int Seed;
        public string SourceAssemblyPath;
        public string OutputAssemblyPath;
        public long TotalElapsedMs;
        public int RemovedPdbFiles;
        public List<PassReportEntry> Passes = new List<PassReportEntry>();
        public List<SymbolMappingEntry> SymbolMappings = new List<SymbolMappingEntry>();
        public List<string> Notes = new List<string>();

        public string ToReadableText()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== SlappyBird Obfuscation Report ===");
            sb.AppendLine($"Variant       : {VariantName}");
            sb.AppendLine($"Game Mode     : {GameMode}");
            sb.AppendLine($"Timestamp UTC : {TimestampUtc}");
            sb.AppendLine($"Seed          : {Seed}");
            sb.AppendLine($"Output DLL    : {OutputAssemblyPath}");
            sb.AppendLine($"Total Time    : {TotalElapsedMs} ms");
            sb.AppendLine($"Removed PDBs  : {RemovedPdbFiles}");
            sb.AppendLine();

            sb.AppendLine("--- Applied Passes ---");
            if (Passes.Count == 0)
            {
                sb.AppendLine("(None - Plain baseline)");
            }
            else
            {
                foreach (PassReportEntry pass in Passes)
                {
                    sb.AppendLine($"[{pass.PassId}] {pass.DisplayName}: {pass.Summary} ({pass.ElapsedMs} ms)");
                }
            }

            if (Notes.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("--- Notes ---");
                foreach (string note in Notes)
                {
                    sb.AppendLine($"- {note}");
                }
            }

            if (SymbolMappings.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine($"--- Symbol Mappings ({SymbolMappings.Count}) ---");
                foreach (SymbolMappingEntry entry in SymbolMappings)
                {
                    sb.AppendLine($"{entry.Kind,-10} | {entry.Original}  -->  {entry.Obfuscated}");
                }
            }

            return sb.ToString();
        }
    }
}
