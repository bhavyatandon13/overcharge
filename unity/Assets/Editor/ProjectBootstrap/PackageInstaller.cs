using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace ProjectBootstrap
{
    // Installs extra packages via the Package Manager Client API, headless-safe.
    // Run with: Unity -batchmode -projectPath <path> -executeMethod ProjectBootstrap.PackageInstaller.Install -logFile -
    // (no -quit: the request is async, so the script calls EditorApplication.Exit itself.)
    public static class PackageInstaller
    {
        // The template already has Input System, URP, Test Framework, uGUI (TextMeshPro) and Cinemachine.
        static readonly string[] PackagesToAdd = { "com.unity.splines" };

        static AddAndRemoveRequest _request;
        static double _deadline;

        public static void Install()
        {
            _request = Client.AddAndRemove(packagesToAdd: PackagesToAdd);
            _deadline = EditorApplication.timeSinceStartup + 600;
            EditorApplication.update += Poll;
        }

        static void Poll()
        {
            if (_request == null) return;
            if (!_request.IsCompleted)
            {
                if (EditorApplication.timeSinceStartup > _deadline)
                {
                    EditorApplication.update -= Poll;
                    Debug.LogError("[PackageInstaller] Timed out waiting for UPM.");
                    EditorApplication.Exit(2);
                }
                return;
            }
            EditorApplication.update -= Poll;
            if (_request.Status == StatusCode.Success)
            {
                Debug.Log("[PackageInstaller] Resolved: " + string.Join(", ", _request.Result.Select(p => p.name + "@" + p.version)));
                EditorApplication.Exit(0);
            }
            else
            {
                Debug.LogError("[PackageInstaller] Failed: " + _request.Error?.message);
                EditorApplication.Exit(1);
            }
        }
    }
}
