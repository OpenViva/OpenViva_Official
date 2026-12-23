using System.Collections.Generic;
using UnityEngine;

namespace Viva.CharacterFramework
{
    public sealed class HandFingerRig
    {
        public const int Fingers = 5;
        public const int Joints = 3;

        private static readonly string[][] FingerKeywords =
        {
            new[] {"thumb1_r"},
            new[] {"index1_r"},
            new[] {"middle1_r"},
            new[] {"ring1_r"},
            new[] {"pinky1_r", "little" },
        };

        private readonly Transform[] bones = new Transform[Fingers * Joints];
        private readonly Quaternion[] rest = new Quaternion[Fingers * Joints];
        private readonly Vector3 curlAxis;
        private readonly float degreesPerJoint;
        private readonly bool invertCurl;

        public bool IsValid { get; private set; }
        public string Report { get; private set; }

        public HandFingerRig(Transform wrist, Transform[] manual, Vector3 curlAxis, float degreesPerJoint, bool invertCurl)
        {
            this.curlAxis = curlAxis.sqrMagnitude > 1e-6f ? curlAxis.normalized : Vector3.right;
            this.degreesPerJoint = degreesPerJoint;
            this.invertCurl = invertCurl;

            List<string> log = new List<string>();
            int missing = 0;
            for (int f = 0; f < Fingers; f++)
            {
                Transform[] chain = FindChain(wrist, FingerKeywords[f]);
                for (int j = 0; j < Joints; j++)
                {
                    int i = f * Joints + j;
                    Transform bone = manual != null && i < manual.Length && manual[i] != null ? manual[i] : (chain != null ? chain[j] : null);
                    bones[i] = bone;
                    if (bone == null)
                    {
                        missing++;
                    }
                    else
                    {
                        rest[i] = bone.localRotation;
                    }
                    log.Add(chain != null ? $"{FingerKeywords[f][0]}: {chain[01].name}" : $"{FingerKeywords[f][0]}: not found");
                }
            }

            IsValid = missing == 0;
            Report = IsValid ? string.Join(", ", log) : $"{missing} finger bones missing. " + string.Join(", ", log);
        }

        private static Transform[] FindChain(Transform wrist, string[] keywords)
        {
            if (wrist == null) return null;

            Transform start = null;
            Queue<Transform> queue = new();
            queue.Enqueue(wrist);
            while (queue.Count > 0 && start == null)
            {
                Transform t = queue.Dequeue();
                for (int c = 0; c < t.childCount; c++)
                {
                    Transform child = t.GetChild(c);
                    if (Matches(child.name, keywords))
                    {
                        start = child;
                        break;
                    }
                }
            }
            if (start == null) return null;

            Transform[] chain = new Transform[Joints];
            chain[0] = start;
            for (int j = 1; j < Joints; j++)
            {
                if (chain[j - 1].childCount == 0)
                {
                    return null;
                }
                chain[j] = chain[j - 1].GetChild(0);
            }
            return chain;
        }

        private static bool Matches(string name, string[] keywords)
        {
            string lower = name.ToLowerInvariant();
            foreach (string k in keywords)
            {
                if (lower.Contains(k))
                {
                    return true;
                }
            }

            return false;
        }

        public void Apply(float[] curls)
        {
            if (!IsValid || curls == null) return;

            float sign = invertCurl ? -1 : 1f;
            for (int f = 0; f < Fingers; f++)
            {
                float curl = Mathf.Clamp01(curls[f]);
                for (int j = 0; j < Joints; j++)
                {
                    int i = f * Joints + j;
                    if (bones[i] == null) continue;

                    bones[i].localRotation = rest[i] * Quaternion.AngleAxis(sign * curl * degreesPerJoint, curlAxis);
                }
            }
        }

        public void Reset()
        {
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] != null)
                {
                    bones[i].localRotation = rest[i];
                }
            }
        }
    }
}