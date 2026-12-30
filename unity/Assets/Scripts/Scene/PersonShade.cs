#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.SceneData;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// Soft dark spots on the ground below the parts of a person that touch it (T-483, version 3's <c>PeopleShade</c>): the feet of a standing one, the body of a lying
    /// one. A spot fades with the height of its bone (<see cref="ShadeSpots"/>). For the eye only.
    /// </summary>
    public sealed class PersonShade
    {
        private readonly List<(ShadeSpot Spot, Transform Bone, MeshRenderer Shade)> _spots = new List<(ShadeSpot, Transform, MeshRenderer)>();
        private readonly GameObject _model;

        /// <summary>The spots of the person <paramref name="model"/>, under <paramref name="parent"/>, which stays upright on the ground.</summary>
        public PersonShade(GameObject model, Transform parent, SceneCards cards)
        {
            _model = model;
            var bones = model.GetComponentsInChildren<Transform>(true);
            var root = SceneView.Holder("Contact shade", parent);
            foreach (var spot in ShadeSpots.All)
            {
                if (bones.FirstOrDefault(b => CasualtyRig.Plain(b.name) == CasualtyRig.Plain(spot.Bone)) is { } bone && bone != null)
                {
                    _spots.Add((spot, bone, cards.Flat($"Shade {spot.Bone}", root)));
                }
            }
        }

        /// <summary>How dark the spot below <paramref name="bone"/> is, 0 to 1 as in version 3; 0 while it is not drawn.</summary>
        public float Darkness(string bone) => _spots.Where(s => s.Spot.Bone == bone && s.Shade.enabled).Select(s => s.Spot.Darkness(s.Bone.position.y)).FirstOrDefault();

        /// <summary>Puts the spots below the bones where they are now.</summary>
        public void Follow()
        {
            for (var i = 0; i < _spots.Count; i++)
            {
                var (spot, bone, shade) = _spots[i];
                var at = bone.position;
                var dark = _model.activeInHierarchy ? spot.Darkness(at.y) : 0;
                shade.enabled = dark > 0.005f;
                if (!shade.enabled)
                {
                    continue;
                }
                var along = Vector3.ProjectOnPlane(bone.up, Vector3.up);
                along = along.sqrMagnitude > 1e-6f ? along.normalized : Vector3.forward;
                at += along * spot.Ahead;
                at.y = ShadeSpots.LiftM + 0.0002f * i;
                shade.transform.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.down, along)); // the quad looks up, its height lies along the bone
                shade.transform.localScale = new Vector3(spot.Width, spot.Length, 1);
                if (shade.sharedMaterial is { } material && material != null)
                {
                    material.color = new Color(0, 0, 0, (float)ToneMap.Shadow(dark));
                }
            }
        }
    }
}
