#nullable enable

using System;
using System.Collections.Generic;

namespace HvGame.SceneData
{
    /// <summary>What version 3's code takes from a newer .NET library than Unity's.</summary>
    internal static class Compat
    {
        /// <summary>Sine and cosine of an angle in radians.</summary>
        public static (float Sin, float Cos) SinCos(float angle) => (MathF.Sin(angle), MathF.Cos(angle));

        /// <summary>Sine and cosine of an angle in radians.</summary>
        public static (double Sin, double Cos) SinCos(double angle) => (Math.Sin(angle), Math.Cos(angle));

        /// <summary>The triangles of a list of corners, three each.</summary>
        public static IEnumerable<int[]> Triples(this int[] index)
        {
            for (var t = 0; t + 2 < index.Length; t += 3)
            {
                yield return new[] { index[t], index[t + 1], index[t + 2] };
            }
        }
    }
}

namespace System.Runtime.CompilerServices
{
    /// <summary>C# 9's records need this class; Unity's library does not have it.</summary>
    internal static class IsExternalInit
    {
    }
}
