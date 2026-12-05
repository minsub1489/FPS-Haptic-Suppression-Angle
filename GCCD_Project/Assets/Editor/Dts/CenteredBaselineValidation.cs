using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System;
using UnityEditor.Build.Reporting;
using GCCD.Dts;
namespace GCCD.Editor
{
    public static class CenteredBaselineValidation
    {
        public static void Run(){EditorSceneManager.OpenScene(DtsProjectBuilder.ScenePath);UnityEngine.Object.FindFirstObjectByType<ExperimentPlatform>().gameObject.AddComponent<CenteredBaselineProbe>();EditorApplication.isPlaying=true;}
        public static void BuildBoth(){Build(BuildTarget.StandaloneWindows64,"Builds/GCCD-Centered/Windows/GCCD.exe");Build(BuildTarget.StandaloneOSX,"Builds/GCCD-Centered/macOS/GCCD.app");}
        static void Build(BuildTarget target,string path){var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{DtsProjectBuilder.ScenePath},target=target,locationPathName=path,options=BuildOptions.None});if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Centered build failed: "+target);Debug.Log("CENTERED_BUILD_PASS "+target+" "+report.summary.totalSize);}
    }
}
