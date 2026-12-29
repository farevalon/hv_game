#nullable enable

using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;

namespace HvGame.Editor
{
    /// <summary>
    /// Leaves the shader of the desktop's worker (T-422) out of a browser build: version 2 keeps its plain worker, and the shader would only
    /// make its download larger.
    /// </summary>
    public sealed class WebWorkerShaders : IPreprocessShaders
    {
        private const string DesktopOnly = "Universal Render Pipeline/Particles/Lit";

        /// <inheritdoc/>
        public int callbackOrder => 0;

        /// <inheritdoc/>
        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.WebGL && shader.name == DesktopOnly)
            {
                data.Clear();
            }
        }
    }
}
