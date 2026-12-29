#nullable enable

using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;

namespace HvGame.Editor
{
    /// <summary>
    /// Leaves the shaders of the desktop version (T-421) out of a browser build: version 2 draws everything with Simple Lit, and Lit would only
    /// make its download larger.
    /// </summary>
    public sealed class WebShaders : IPreprocessShaders
    {
        private const string DesktopOnly = "Universal Render Pipeline/Lit";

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
