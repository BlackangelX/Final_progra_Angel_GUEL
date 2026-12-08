using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class FinalProjectBuild
{
    [MenuItem("Tools/Proyecto Final/Construir proyecto Windows")]
    public static void BuildWindows()
    {
        string projectRoot = Directory.GetParent(UnityEngine.Application.dataPath).FullName;
        string outputDirectory = Path.Combine(projectRoot, "Builds", "Windows");
        string executablePath = Path.Combine(outputDirectory, "ProyectoFinalMultijugador.exe");
        Directory.CreateDirectory(outputDirectory);

        string[] scenes =
        {
            "Assets/Scenes/SampleScene.unity",
            "Assets/Tareas/LoginCreateAccount/Scenes/inicio y creacion de cuenta.unity"
        };

        EditorBuildSettings.scenes = scenes
            .Select(path => new EditorBuildSettingsScene(path, true))
            .ToArray();

        if (scenes.Length == 0)
            throw new InvalidOperationException("No hay escenas habilitadas en Build Settings.");

        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = executablePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });

        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException(
                $"El build falló: {report.summary.result}, {report.summary.totalErrors} errores.");

        UnityEngine.Debug.Log(
            $"BUILD_FINAL_SUCCESS: {executablePath} ({report.summary.totalSize} bytes)");
    }
}
