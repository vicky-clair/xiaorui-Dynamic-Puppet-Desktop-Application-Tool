using System.Collections.Generic;
using UnityEngine;

namespace U3DFeitian
{
    /// <summary>
    /// Lightweight Verlet / SpringBone physics for Dunhuang Feitian silk ribbon bone chains
    /// (e.g. Ribbon_L_01..08 and Ribbon_R_01..08). Works on PC and Mobile with zero external plugins.
    /// </summary>
    public class FeitianRibbonSpringBone : MonoBehaviour
    {
        [Header("Ribbon Roots (assign Ribbon_L_01, Ribbon_R_01, etc.)")]
        public List<Transform> ribbonRoots = new List<Transform>();

        [Header("Physics Tuning")]
        [Range(0.01f, 0.99f)] public float stiffness = 0.22f;
        [Range(0.01f, 0.99f)] public float drag = 0.12f;
        public Vector3 gravity = new Vector3(0f, -0.35f, 0f);

        [Header("Celestial Wind Wave")]
        public Vector3 windDirection = new Vector3(0f, 0.25f, -1.0f);
        public float windStrength = 1.6f;
        public float windFrequency = 2.4f;
        public float wavePhasePerBone = 0.65f;

        private class BoneNode
        {
            public Transform transform;
            public Transform child;
            public Vector3 prevTipPos;
            public Vector3 currTipPos;
            public Quaternion initialLocalRot;
            public Vector3 localAimAxis;
            public float boneLength;
            public int depth;
        }

        private readonly List<BoneNode> _nodes = new List<BoneNode>();

        private void Start()
        {
            InitializeChains();
        }

        [ContextMenu("Rebuild Ribbon Chains")]
        public void InitializeChains()
        {
            _nodes.Clear();
            foreach (var root in ribbonRoots)
            {
                if (root == null) continue;
                CollectChain(root, 0);
            }
        }

        private void CollectChain(Transform bone, int depth)
        {
            if (bone.childCount == 0) return;
            Transform child = bone.GetChild(0);
            Vector3 localDir = child.localPosition;
            float len = localDir.magnitude;
            if (len < 0.001f) return;

            _nodes.Add(new BoneNode
            {
                transform = bone,
                child = child,
                prevTipPos = child.position,
                currTipPos = child.position,
                initialLocalRot = bone.localRotation,
                localAimAxis = localDir.normalized,
                boneLength = len,
                depth = depth
            });

            CollectChain(child, depth + 1);
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0.0001f) return;
            float dtSq = dt * dt;
            Vector3 windDirNorm = windDirection.sqrMagnitude > 0.0001f ? windDirection.normalized : Vector3.back;
            float time = Time.time;

            for (int i = 0; i < _nodes.Count; i++)
            {
                var n = _nodes[i];
                if (n.transform == null) continue;

                // Restore bind pose to compute rest target tip position
                n.transform.localRotation = n.initialLocalRot;
                Vector3 bonePos = n.transform.position;
                Vector3 restDirWorld = n.transform.TransformDirection(n.localAimAxis);
                Vector3 restTipPos = bonePos + restDirWorld * n.boneLength;

                // Verlet integration
                Vector3 velocity = (n.currTipPos - n.prevTipPos) * (1f - drag);
                n.prevTipPos = n.currTipPos;

                // Sinusoidal silk wave along ribbon depth
                float wave = Mathf.Sin(time * windFrequency - n.depth * wavePhasePerBone);
                Vector3 lateral = Vector3.Cross(windDirNorm, Vector3.up).normalized;
                Vector3 windForce = (windDirNorm * (0.7f + 0.3f * wave) + lateral * (0.45f * wave)) * windStrength;
                Vector3 stiffnessForce = (restTipPos - n.currTipPos) * (stiffness * 60f);

                n.currTipPos += velocity + (gravity + windForce + stiffnessForce) * dtSq;

                // Length constraint
                Vector3 aimDir = (n.currTipPos - bonePos);
                if (aimDir.sqrMagnitude > 0.000001f)
                {
                    aimDir.Normalize();
                    n.currTipPos = bonePos + aimDir * n.boneLength;
                    Quaternion deltaRot = Quaternion.FromToRotation(restDirWorld, aimDir);
                    n.transform.rotation = deltaRot * n.transform.rotation;
                }
            }
        }
    }
}
