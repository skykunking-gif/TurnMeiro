using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace TurnMeiro.EditorTools
{
    /// <summary>
    /// unityroom 向けの WebGL ビルド。メニュー「TurnMeiro / unityroom 用 WebGL ビルド」から実行する。
    /// 出力：Builds/WebGL/Build/ の4ファイル（.loader.js / .data.gz / .framework.js.gz / .wasm.gz）を unityroom にアップロードする。
    /// </summary>
    public static class WebGLBuild
    {
        public const string OutputDir = "Builds/WebGL";
        const string Scene = "Assets/Scenes/TurnMeiro.unity";

        [MenuItem("TurnMeiro/unityroom 用 WebGL ビルド")]
        public static void BuildFromMenu()
        {
            var report = Build();
            if (report.summary.result == BuildResult.Succeeded)
                EditorUtility.RevealInFinder(Path.Combine(OutputDir, "Build"));
        }

        /// <summary>unityroom が受け付ける形に Player Settings を合わせる（何度実行しても同じ結果）。</summary>
        public static void ApplySettings()
        {
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip; // unityroom は .gz を受け付ける
            PlayerSettings.WebGL.decompressionFallback = false;                  // ON だと拡張子が .unityweb になりアップロードできない
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.template = "APPLICATION:Default";
            PlayerSettings.runInBackground = false;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Minimal);
        }

        public static BuildReport Build()
        {
            ApplySettings();
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                locationPathName = OutputDir,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(opts);
            var s = report.summary;
            Debug.Log($"[WebGLBuild] {s.result}  size={s.totalSize / 1024f / 1024f:F1}MB  time={s.totalTime}  errors={s.totalErrors}  → {Path.GetFullPath(OutputDir)}");
            return report;
        }

        /// <summary>コマンドライン用：Unity -batchmode -quit -executeMethod TurnMeiro.EditorTools.WebGLBuild.BuildCI</summary>
        public static void BuildCI()
        {
            var r = Build();
            EditorApplication.Exit(r.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
