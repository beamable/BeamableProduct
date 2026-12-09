using System;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;

namespace SmallerJsonCompare
{
	/// <summary>
	/// Builds the player the comparison runs in: macOS, not a development build, with Mono (CoreCLR from Unity 7 on).
	///   Unity -batchmode -nographics -quit -projectPath . -executeMethod SmallerJsonCompare.BuildBench.Build -benchPlayer out.app
	/// </summary>
	public static class BuildBench
	{
		public static void Build()
		{
			string[] args = Environment.GetCommandLineArgs();
			string player = "Build/Bench.app";
			for (int i = 0; i < args.Length - 1; i++)
			{
				if (args[i] == "-benchPlayer")
				{
					player = args[i + 1];
				}
			}

			var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
			EditorSceneManager.SaveScene(scene, "Assets/Main.unity");

			// a player is not a development build unless it is asked for, but say so anyway, and
			// ask for optimized script assemblies: the Unity 7 alpha otherwise builds them as debug.
			EditorUserBuildSettings.development = false;
			EditorUserBuildSettings.allowDebugging = false;
			UnityEditor.Compilation.CompilationPipeline.codeOptimization = UnityEditor.Compilation.CodeOptimization.Release;
#if !UNITY_7000_0_OR_NEWER
			// Unity 7 has one backend for a desktop player, CoreCLR, and needs no choice.
			PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
#endif
			var options = new BuildPlayerOptions
			{
				scenes = new[] { "Assets/Main.unity" },
				locationPathName = player,
				target = BuildTarget.StandaloneOSX,
				options = BuildOptions.None
			};
			BuildReport report = BuildPipeline.BuildPlayer(options);
			if (report.summary.result != BuildResult.Succeeded)
			{
				UnityEngine.Debug.LogError("the build failed: " + report.summary.result);
				EditorApplication.Exit(1);
			}
		}
	}
}
