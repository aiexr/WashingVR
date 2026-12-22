using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.PackageManager;

namespace WashingVR.Editor
{
    // Add readable notices before signing. Never copy an entire package or its local paths.
    public sealed class PlayerNotices : BuildPlayerProcessor
    {
        public override int callbackOrder => 0;

        public override void PrepareForBuild(BuildPlayerContext context)
        {
            var target = context.BuildPlayerOptions.target;
            var platform = target == BuildTarget.Android ? "Android-IL2CPP" :
                target == BuildTarget.StandaloneWindows64 ? "Windows-Mono" : null;
            if (platform == null) return;

            var backend = target == BuildTarget.Android ? ScriptingImplementation.IL2CPP : ScriptingImplementation.Mono2x;
            var namedTarget = target == BuildTarget.Android ? NamedBuildTarget.Android : NamedBuildTarget.Standalone;
            var report = $"Player-{platform}-{UnityEngine.Application.unityVersion}.pdf";
            if (PlayerSettings.GetScriptingBackend(namedTarget) != backend || !File.Exists("Licenses/" + report))
            {
                if ((context.BuildPlayerOptions.options & BuildOptions.Development) != 0) return;
                throw new BuildFailedException($"Check the player backend and Unity notice report: {report}");
            }
            context.AddAdditionalPathToStreamingAssets("Licenses/" + report, report);

            const string output = "Library/WashingVR-Licenses.txt";
            var text = new StringBuilder();
            void Include(string path)
            {
                var body = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(body))
                    throw new BuildFailedException($"Empty license file: {path}");
                text.AppendLine(body).AppendLine();
            }

            text.AppendLine("WashingVR");
            Include("LICENSE");
            text.AppendLine("SimaiSharp");
            Include("Assets/ThirdParty/SimaiSharp/LICENSE.md");
            Include("Licenses/LilitaOne-OFL.txt");
            Include("Licenses/VarelaRound-OFL.txt");
            Include("Licenses/NotoSansJP-OFL.txt");
            Include("Licenses/unity-companion-license.txt");
            Include("Licenses/unity-package-distribution-license.txt");
            Include("Licenses/unity-packages.txt");

            text.AppendLine("Resolved packages");
            foreach (var package in PackageInfo.GetAllRegisteredPackages().OrderBy(p => p.name, StringComparer.Ordinal))
            {
                text.AppendLine($"{package.name}@{package.version}");
                if (string.IsNullOrEmpty(package.resolvedPath) || !Directory.Exists(package.resolvedPath))
                    continue;
                foreach (var path in Directory.GetFiles(package.resolvedPath).OrderBy(p => p, StringComparer.Ordinal))
                {
                    var name = Path.GetFileNameWithoutExtension(path).Replace(" ", "").Replace("-", "")
                        .Replace("_", "").ToLowerInvariant();
                    if (name != "license" && name != "notice" && name != "thirdpartynotices") continue;
                    var ext = Path.GetExtension(path).ToLowerInvariant();
                    if (ext == "" || ext == ".md" || ext == ".txt") Include(path);
                }
            }

            text.AppendLine((context.BuildPlayerOptions.options & BuildOptions.Development) == 0
                ? "WashingVR release build" : "WashingVR development build");
            File.WriteAllText(output, text.ToString());
            context.AddAdditionalPathToStreamingAssets(output, "WashingVR-Licenses.txt");
        }
    }
}
