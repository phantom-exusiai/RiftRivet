using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RiftRivet.Editor
{
    public sealed class ClassicAudioCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            for (int i = 0; i < 50; i++)
            {
                string path = $"Assets/RiftRivet/Resources/Classics/{i:D2}.ogg";
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null || clip.length <= 0 || clip.loadType != AudioClipLoadType.Streaming)
                    throw new BuildFailedException($"Missing or invalid streaming track {path}. " +
                        "Restore the tracked .meta files, run Tools/Restore-Classics.ps1 and refresh Unity.");
            }
        }
    }
}
