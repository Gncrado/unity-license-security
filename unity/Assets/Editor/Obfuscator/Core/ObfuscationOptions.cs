using System;

namespace SlappyBird.Editor.Obfuscator.Core
{
    public enum TargetGameMode
    {
        LocalLicense,
        ServerApi
    }

    public enum NamingStyle
    {
        ShortAlpha,
        ConfusingIl0O,
        HashedHex
    }

    public enum ObfuscationPreset
    {
        Plain,
        RenamedOnly,
        StringsAndConstants,
        ControlFlow,
        ProxyAndDecoys,
        FullProtection,
        Custom
    }

    [Serializable]
    public sealed class ObfuscationOptions
    {
        public string VariantName = "full";
        public TargetGameMode GameMode = TargetGameMode.LocalLicense;
        public int Seed = 20261214;

        // Pass 1: Symbol Renaming
        public bool EnableSymbolRenaming = true;
        public NamingStyle NamingStyle = NamingStyle.ConfusingIl0O;
        public bool StripNamespaces = true;
        public bool RenameParameters = true;

        // Pass 2: String Encryption
        public bool EnableStringEncryption = true;

        // Pass 3: Constant Encoding
        public bool EnableConstantEncoding = true;
        public bool EncodeInt32 = true;
        public bool EncodeInt64 = true;

        // Pass 4: Control Flow Obfuscation
        public bool EnableControlFlowObfuscation = true;
        public bool EnableControlFlowFlattening = true;
        public bool EnableOpaquePredicates = true;

        // Pass 5: Proxy Call Indirection & Decoy / Dead Code
        public bool EnableProxyAndDecoys = true;
        public bool EnableProxyCalls = true;
        public bool EnableDecoyInjection = true;
        public int DecoyClassCount = 3;
        public bool EnableDeadCode = true;

        // Output hygiene & reporting
        public bool StripPdbFiles = true;
        public bool WriteMappingReport = true;

        public bool HasAnyPassEnabled()
        {
            return EnableSymbolRenaming
                || EnableStringEncryption
                || EnableConstantEncoding
                || EnableControlFlowObfuscation
                || EnableProxyAndDecoys;
        }

        public ObfuscationOptions Clone()
        {
            return (ObfuscationOptions)MemberwiseClone();
        }

        public static ObfuscationOptions CreatePreset(
            ObfuscationPreset preset,
            TargetGameMode gameMode = TargetGameMode.LocalLicense,
            int seed = 20261214)
        {
            var options = new ObfuscationOptions
            {
                GameMode = gameMode,
                Seed = seed,
                EnableSymbolRenaming = false,
                EnableStringEncryption = false,
                EnableConstantEncoding = false,
                EnableControlFlowObfuscation = false,
                EnableControlFlowFlattening = false,
                EnableOpaquePredicates = false,
                EnableProxyAndDecoys = false,
                EnableProxyCalls = false,
                EnableDecoyInjection = false,
                EnableDeadCode = false,
                StripPdbFiles = true,
                WriteMappingReport = true
            };

            string suffix = gameMode == TargetGameMode.ServerApi ? "-server" : "";

            switch (preset)
            {
                case ObfuscationPreset.Plain:
                    options.VariantName = "plain" + suffix;
                    options.StripPdbFiles = false;
                    break;

                case ObfuscationPreset.RenamedOnly:
                    options.VariantName = "renamed" + suffix;
                    options.EnableSymbolRenaming = true;
                    options.NamingStyle = NamingStyle.ConfusingIl0O;
                    options.StripNamespaces = true;
                    options.RenameParameters = true;
                    break;

                case ObfuscationPreset.StringsAndConstants:
                    options.VariantName = "strings-constants" + suffix;
                    options.EnableStringEncryption = true;
                    options.EnableConstantEncoding = true;
                    options.EncodeInt32 = true;
                    options.EncodeInt64 = true;
                    break;

                case ObfuscationPreset.ControlFlow:
                    options.VariantName = "control-flow" + suffix;
                    options.EnableControlFlowObfuscation = true;
                    options.EnableControlFlowFlattening = true;
                    options.EnableOpaquePredicates = true;
                    break;

                case ObfuscationPreset.ProxyAndDecoys:
                    options.VariantName = "proxy-decoys" + suffix;
                    options.EnableProxyAndDecoys = true;
                    options.EnableProxyCalls = true;
                    options.EnableDecoyInjection = true;
                    options.DecoyClassCount = 3;
                    options.EnableDeadCode = true;
                    break;

                case ObfuscationPreset.FullProtection:
                default:
                    options.VariantName = "full" + suffix;
                    options.EnableSymbolRenaming = true;
                    options.NamingStyle = NamingStyle.ConfusingIl0O;
                    options.StripNamespaces = true;
                    options.RenameParameters = true;
                    options.EnableStringEncryption = true;
                    options.EnableConstantEncoding = true;
                    options.EncodeInt32 = true;
                    options.EncodeInt64 = true;
                    options.EnableControlFlowObfuscation = true;
                    options.EnableControlFlowFlattening = true;
                    options.EnableOpaquePredicates = true;
                    options.EnableProxyAndDecoys = true;
                    options.EnableProxyCalls = true;
                    options.EnableDecoyInjection = true;
                    options.DecoyClassCount = 3;
                    options.EnableDeadCode = true;
                    break;
            }

            return options;
        }
    }
}
