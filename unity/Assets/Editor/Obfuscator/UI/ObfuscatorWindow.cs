using System;
using System.Collections.Generic;
using System.IO;
using SlappyBird.Editor.Obfuscator.Core;
using UnityEditor;
using UnityEngine;

namespace SlappyBird.Editor.Obfuscator.UI
{
    /// <summary>
    /// Modular Unity Editor UI for configuring, building, and comparing obfuscated SlappyBird builds.
    /// Open from Unity menu: SlappyBird -> Obfuscator Studio.
    /// </summary>
    public sealed class ObfuscatorWindow : EditorWindow
    {
        private ObfuscationPreset selectedPreset = ObfuscationPreset.FullProtection;
        private ObfuscationOptions options = ObfuscationOptions.CreatePreset(ObfuscationPreset.FullProtection);
        private ObfuscationReport lastReport;
        private Vector2 scrollPosition;
        private string statusBanner = "";
        private MessageType statusType = MessageType.Info;

        [MenuItem("SlappyBird/Obfuscator Studio", priority = 1)]
        public static void OpenWindow()
        {
            var window = GetWindow<ObfuscatorWindow>("SlappyBird Obfuscator");
            window.minSize = new Vector2(560, 680);
            window.Show();
        }

        private void OnGUI()
        {
            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);

            DrawHeader();
            EditorGUILayout.Space(6);
            DrawPresetBar();
            EditorGUILayout.Space(6);
            DrawTargetSettings();
            EditorGUILayout.Space(6);
            DrawModularPasses();
            EditorGUILayout.Space(8);
            DrawActionButtons();

            if (!string.IsNullOrEmpty(statusBanner))
            {
                EditorGUILayout.Space(6);
                EditorGUILayout.HelpBox(statusBanner, statusType);
            }

            if (lastReport != null)
            {
                EditorGUILayout.Space(8);
                DrawLastReport();
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawHeader()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            GUILayout.Label("SlappyBird Modüler IL Obfuscator (Mono.Cecil)", EditorStyles.boldLabel);
            GUILayout.Label(
                "Unity 6000.3.11f1 Mono build'leri üzerinde seçilebilir obfuscation katmanları uygular. " +
                "Kaynak C# dosyalarını değiştirmeden yalnızca Assembly-CSharp.dll çıktısını dönüştürür.",
                EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.EndVertical();
        }

        private void DrawPresetBar()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            GUILayout.Label("1. Hazır Deney Profilleri (Preset)", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();
            DrawPresetButton("Plain (Temel)", ObfuscationPreset.Plain);
            DrawPresetButton("Sadece İsim", ObfuscationPreset.RenamedOnly);
            DrawPresetButton("String + Sabit", ObfuscationPreset.StringsAndConstants);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            DrawPresetButton("Kontrol Akışı", ObfuscationPreset.ControlFlow);
            DrawPresetButton("Proxy + Tuzak", ObfuscationPreset.ProxyAndDecoys);
            DrawPresetButton("Tam Koruma", ObfuscationPreset.FullProtection);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }

        private void DrawPresetButton(string label, ObfuscationPreset preset)
        {
            Color prev = GUI.backgroundColor;
            if (selectedPreset == preset)
            {
                GUI.backgroundColor = new Color(0.65f, 0.92f, 0.55f);
            }

            if (GUILayout.Button(label, GUILayout.Height(26)))
            {
                selectedPreset = preset;
                options = ObfuscationOptions.CreatePreset(preset, options.GameMode, options.Seed);
            }

            GUI.backgroundColor = prev;
        }

        private void DrawTargetSettings()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            GUILayout.Label("2. Build ve Çıktı Ayarları", EditorStyles.boldLabel);

            TargetGameMode newMode = (TargetGameMode)EditorGUILayout.EnumPopup("Oyun Modu", options.GameMode);
            if (newMode != options.GameMode)
            {
                options.GameMode = newMode;
                if (selectedPreset != ObfuscationPreset.Custom)
                {
                    options = ObfuscationOptions.CreatePreset(selectedPreset, newMode, options.Seed);
                }
            }

            options.VariantName = EditorGUILayout.TextField("Varyant Klasör Adı", options.VariantName);
            EditorGUILayout.LabelField("Çıktı Yolu", BuildRunner.GetBuildOutputDirectory(options.VariantName), EditorStyles.miniLabel);

            EditorGUILayout.BeginHorizontal();
            options.Seed = EditorGUILayout.IntField("Deterministik Seed", options.Seed);
            if (GUILayout.Button("Rastgele", GUILayout.Width(80)))
            {
                options.Seed = Environment.TickCount & 0x7FFFFFFF;
            }
            EditorGUILayout.EndHorizontal();

            options.StripPdbFiles = EditorGUILayout.Toggle("PDB / Debug Dosyalarını Temizle", options.StripPdbFiles);
            options.WriteMappingReport = EditorGUILayout.Toggle("Sembol Haritası ve Rapor Kaydet", options.WriteMappingReport);

            EditorGUILayout.EndVertical();
        }

        private void DrawModularPasses()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            GUILayout.Label("3. Modüler Obfuscation Katmanları", EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();

            // Pass 1: Symbol Renaming
            DrawPassSection(
                ref options.EnableSymbolRenaming,
                "Katman 1 — İsim Karartma (Symbol Renaming) [Sıra: 50]",
                "MonoBehaviour/Unity/JsonUtility bağlarını koruyarak sınıf, metot, alan, özellik ve parametre adlarını gizler.",
                () =>
                {
                    options.NamingStyle = (NamingStyle)EditorGUILayout.EnumPopup("İsimlendirme Stili", options.NamingStyle);
                    options.StripNamespaces = EditorGUILayout.Toggle("Namespace'leri Kaldır", options.StripNamespaces);
                    options.RenameParameters = EditorGUILayout.Toggle("Parametre Adlarını Karart", options.RenameParameters);
                });

            // Pass 2: String Encryption
            DrawPassSection(
                ref options.EnableStringEncryption,
                "Katman 2 — String Şifreleme (String Encryption) [Sıra: 20]",
                "\"SB-DEMO\", \"SLAPPYBIRD\", URL ve arayüz metinlerini RVA byte havuzunda şifreleyip çalışma zamanında çözer.",
                null);

            // Pass 3: Constant Encoding
            DrawPassSection(
                ref options.EnableConstantEncoding,
                "Katman 3 — Sayısal Sabit Karartma (Constant Encoding) [Sıra: 30]",
                "Son kullanma tarihleri (2099, 2020), HTTP kodları (401, 403) ve enum değerlerini XOR/aritmetik ifadeye çevirir.",
                () =>
                {
                    options.EncodeInt32 = EditorGUILayout.Toggle("Int32 Sabitlerini Karart", options.EncodeInt32);
                    options.EncodeInt64 = EditorGUILayout.Toggle("Int64 Sabitlerini Karart", options.EncodeInt64);
                });

            // Pass 4: Control Flow Obfuscation
            DrawPassSection(
                ref options.EnableControlFlowObfuscation,
                "Katman 4 — Kontrol Akışı Karartma (Control Flow) [Sıra: 40]",
                "Metot akışını XOR anahtarlı switch durum makinesine düzleştirir ve çalışma zamanlı opak önermeler ekler.",
                () =>
                {
                    options.EnableControlFlowFlattening = EditorGUILayout.Toggle("Control Flow Flattening (Switch)", options.EnableControlFlowFlattening);
                    options.EnableOpaquePredicates = EditorGUILayout.Toggle("Opak Önermeler (Opaque Predicates)", options.EnableOpaquePredicates);
                });

            // Pass 5: Proxy Calls & Decoys
            DrawPassSection(
                ref options.EnableProxyAndDecoys,
                "Katman 5 — Çağrı Yönlendirme ve Sahte Kod (Proxy & Decoys) [Sıra: 10]",
                "Metot çağrılarını aracı (proxy) metotlardan geçirir, sahte lisans doğrulayıcı sınıflar ve ölü çağrılar ekler.",
                () =>
                {
                    options.EnableProxyCalls = EditorGUILayout.Toggle("Çağrı Yönlendirme (Proxy Hub)", options.EnableProxyCalls);
                    options.EnableDecoyInjection = EditorGUILayout.Toggle("Sahte Lisans Sınıfları (Decoys)", options.EnableDecoyInjection);
                    if (options.EnableDecoyInjection)
                    {
                        options.DecoyClassCount = EditorGUILayout.IntSlider("Sahte Sınıf Sayısı", options.DecoyClassCount, 1, 6);
                        options.EnableDeadCode = EditorGUILayout.Toggle("Gerçek Metotlara Sahte Çağrı Ekle", options.EnableDeadCode);
                    }
                });

            if (EditorGUI.EndChangeCheck())
            {
                selectedPreset = ObfuscationPreset.Custom;
            }

            EditorGUILayout.EndVertical();
        }

        private static void DrawPassSection(ref bool enabled, string title, string description, Action drawSubOptions)
        {
            EditorGUILayout.BeginVertical("box");
            enabled = EditorGUILayout.ToggleLeft(title, enabled, EditorStyles.boldLabel);
            EditorGUILayout.LabelField(description, EditorStyles.wordWrappedMiniLabel);

            if (enabled && drawSubOptions != null)
            {
                EditorGUI.indentLevel++;
                drawSubOptions();
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawActionButtons()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            GUILayout.Label("4. Build ve Çalıştırma", EditorStyles.boldLabel);

            string plainSourceDir = GetDefaultPlainBuildDir();
            bool hasPlainSource = BuildRunner.HasValidBuild(plainSourceDir);

            Color prev = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.55f, 0.85f, 1.0f);
            if (GUILayout.Button("Sıfırdan Unity Build Al & Obfuscate Et", GUILayout.Height(34)))
            {
                RunAction(() =>
                {
                    lastReport = BuildRunner.BuildFreshAndObfuscate(options.Clone());
                    SetStatus($"Build ve obfuscation tamamlandı: {lastReport.VariantName} ({lastReport.TotalElapsedMs} ms)", MessageType.Info);
                });
            }
            GUI.backgroundColor = prev;

            EditorGUI.BeginDisabledGroup(!hasPlainSource || !options.HasAnyPassEnabled());
            if (GUILayout.Button($"Mevcut Temel Build'den Hızlı Üret (< 1 sn)  [{Path.GetFileName(plainSourceDir)}]", GUILayout.Height(28)))
            {
                RunAction(() =>
                {
                    lastReport = BuildRunner.CloneAndObfuscate(plainSourceDir, options.Clone());
                    SetStatus($"Hızlı varyant üretildi: {lastReport.VariantName} ({lastReport.TotalElapsedMs} ms)", MessageType.Info);
                });
            }
            EditorGUI.EndDisabledGroup();

            if (!hasPlainSource)
            {
                EditorGUILayout.LabelField(
                    $"Not: Hızlı klonlama için önce '{Path.GetFileName(plainSourceDir)}' temel build'i oluşturulmalıdır.",
                    EditorStyles.miniLabel);
            }

            EditorGUILayout.Space(4);
            if (GUILayout.Button("Tüm 6 Deney Profilini Toplu Üret (Plain + 5 Varyant)", GUILayout.Height(30)))
            {
                RunAction(() =>
                {
                    List<ObfuscationReport> all = BuildRunner.BuildAllPresets(
                        options.GameMode,
                        options.Seed,
                        reuseExistingPlainBuild: hasPlainSource);
                    if (all.Count > 0)
                    {
                        lastReport = all[all.Count - 1];
                    }
                    SetStatus($"Toplam {all.Count} deney build'i üretildi! Özet rapor obfuscation-reports/ klasöründe.", MessageType.Info);
                });
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawLastReport()
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            GUILayout.Label($"Son Çalıştırma Özeti — {lastReport.VariantName}", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Süre", $"{lastReport.TotalElapsedMs} ms | Silinen PDB: {lastReport.RemovedPdbFiles}");

            if (lastReport.Passes.Count == 0)
            {
                EditorGUILayout.LabelField("Uygulanan Katman", "Yok (Plain temel build)");
            }
            else
            {
                foreach (PassReportEntry pass in lastReport.Passes)
                {
                    EditorGUILayout.LabelField(pass.DisplayName, $"{pass.Summary} ({pass.ElapsedMs} ms)", EditorStyles.miniLabel);
                }
            }

            if (lastReport.SymbolMappings.Count > 0)
            {
                EditorGUILayout.Space(4);
                GUILayout.Label($"Öne Çıkan Sembol Eşleşmeleri (Toplam {lastReport.SymbolMappings.Count}):", EditorStyles.miniBoldLabel);
                int shown = 0;
                foreach (SymbolMappingEntry entry in lastReport.SymbolMappings)
                {
                    if (entry.Original.Contains("DemoLicenses") ||
                        entry.Original.Contains("ValidateLicense") ||
                        entry.Original.Contains("AuthorizeRound") ||
                        entry.Original.Contains("ServerApi"))
                    {
                        EditorGUILayout.LabelField($"{entry.Kind}: {entry.Original}", $"-> {entry.Obfuscated}", EditorStyles.miniLabel);
                        if (++shown >= 8) break;
                    }
                }
            }

            EditorGUILayout.Space(4);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Build Klasörünü Aç"))
            {
                string dir = BuildRunner.GetBuildOutputDirectory(lastReport.VariantName);
                if (Directory.Exists(dir)) EditorUtility.RevealInFinder(dir);
            }
            if (GUILayout.Button("Rapor Klasörünü Aç"))
            {
                string dir = BuildRunner.GetReportDirectory(lastReport.VariantName);
                if (Directory.Exists(dir)) EditorUtility.RevealInFinder(dir);
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }

        private string GetDefaultPlainBuildDir()
        {
            if (options.GameMode == TargetGameMode.ServerApi)
            {
                string serverApiDir = BuildRunner.GetBuildOutputDirectory("server-api");
                if (BuildRunner.HasValidBuild(serverApiDir))
                {
                    return serverApiDir;
                }
                return BuildRunner.GetBuildOutputDirectory("plain-server");
            }

            return BuildRunner.GetBuildOutputDirectory("plain");
        }

        private void RunAction(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogException(ex);
                SetStatus($"Hata: {ex.Message}", MessageType.Error);
            }
        }

        private void SetStatus(string message, MessageType type)
        {
            statusBanner = message;
            statusType = type;
            Repaint();
        }
    }
}
