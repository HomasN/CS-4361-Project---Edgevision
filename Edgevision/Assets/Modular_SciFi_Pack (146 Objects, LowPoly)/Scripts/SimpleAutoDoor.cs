using System.Collections.Generic;
using UnityEngine;

namespace ModularSciFiPack
{
    /// <summary>
    /// Opens a Door*_Open prefab when the player comes close: the leaves (children named *_L and *_R) swing open
    /// away from the player around their hinge, or slide apart, moved from code - no Animator, no layers, no tags.
    /// The player is the main camera unless you set <see cref="opener"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public class SimpleAutoDoor : MonoBehaviour
    {
        public enum Motion { Slide, Swing }

        [Tooltip("How the leaves open: swing around their hinge (away from the player), or slide sideways. Slide suits walls with room beside the door.")]
        public Motion motion = Motion.Swing;
        [Tooltip("The door opens when the opener is closer than this (metres, measured on the floor plane from the door centre).")]
        [Min(0.5f)] public float openDistance = 2.5f;
        [Tooltip("Seconds to open or close fully.")]
        [Min(0.05f)] public float openTime = 0.6f;
        [Tooltip("Part of the leaf width that slides out of the opening (Slide).")]
        [Range(0.3f, 1f)] public float slideAmount = 0.95f;
        [Tooltip("Swing angle in degrees (Swing).")]
        [Range(10f, 120f)] public float swingAngle = 90f;
        [Tooltip("Who opens the door. Empty = the main camera.")]
        public Transform opener;
        [Tooltip("Moving leaves. Empty = children whose name ends with _L or _R.")]
        public List<Transform> leaves = new List<Transform>();

        Vector3[] closedPos;
        Quaternion[] closedRot;
        Vector3[] slideDir;     // local, per leaf
        float[] side;           // -1 left, +1 right
        Vector3 centreLocal;
        float amount;           // 0 closed .. 1 open
        float swingSign = 1f;   // +1 opens towards the door's local +Z, -1 towards -Z
        bool ready;

        /// <summary>0 = closed, 1 = open.</summary>
        public float OpenAmount => amount;

        void Awake() => Init();

        public void Init()
        {
            if (ready) return;
            if (leaves.Count == 0)
                foreach (Transform t in GetComponentsInChildren<Transform>(true))
                {
                    string n = t.name.ToUpperInvariant();
                    if (t != transform && (n.EndsWith("_L") || n.EndsWith("_R"))) leaves.Add(t);
                }
            leaves.RemoveAll(l => l == null);

            // door centre and leaf sizes in the door's local space
            var all = new Bounds(); bool any = false;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var b = LocalBounds(r);
                if (!any) { all = b; any = true; } else all.Encapsulate(b);
            }
            centreLocal = all.center;

            int n2 = leaves.Count;
            closedPos = new Vector3[n2]; closedRot = new Quaternion[n2]; slideDir = new Vector3[n2]; side = new float[n2];
            for (int i = 0; i < n2; i++)
            {
                var leaf = leaves[i];
                closedPos[i] = leaf.localPosition; closedRot[i] = leaf.localRotation;
                var r = leaf.GetComponent<Renderer>();
                var lb = r ? LocalBounds(r) : new Bounds(transform.InverseTransformPoint(leaf.position), Vector3.zero);
                side[i] = lb.center.x < centreLocal.x ? -1f : 1f;
                // offset in the door's local space, converted to the leaf parent's space
                var localOffset = new Vector3(side[i] * lb.size.x * slideAmount, 0, 0);
                var parent = leaf.parent;
                slideDir[i] = parent == transform ? localOffset
                    : parent.InverseTransformVector(transform.TransformVector(localOffset));
            }
            ready = true;
        }

        Bounds LocalBounds(Renderer r)
        {
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return new Bounds(transform.InverseTransformPoint(r.bounds.center), Vector3.zero);
            var mb = mf.sharedMesh.bounds;
            var m = transform.worldToLocalMatrix * r.transform.localToWorldMatrix;
            var b = new Bounds(m.MultiplyPoint3x4(mb.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                b.Encapsulate(m.MultiplyPoint3x4(c));
            }
            return b;
        }

        void Update()
        {
            var who = opener;
            if (who == null && Camera.main != null) who = Camera.main.transform;
            bool near = false;
            if (who != null)
            {
                var c = transform.TransformPoint(centreLocal);
                var d = who.position - c; d.y = 0;
                near = d.sqrMagnitude < openDistance * openDistance;
            }
            float target = near ? 1f : 0f;
            if (near && amount <= 0f && who != null)   // choose the swing side when the door starts to open: away from the opener
                swingSign = transform.InverseTransformPoint(who.position).z > centreLocal.z ? -1f : 1f;
            if (!Mathf.Approximately(amount, target))
                SetOpen(Mathf.MoveTowards(amount, target, Time.deltaTime / openTime));
        }

        /// <summary>Puts the leaves at 0 (closed) .. 1 (open). Also usable in the editor for previews.</summary>
        /// <summary>Swing side for previews: +1 towards the door's local +Z, -1 towards -Z.</summary>
        public void SetSwingSide(float sign) => swingSign = sign >= 0f ? 1f : -1f;

        public void SetOpen(float t)
        {
            Init();
            amount = Mathf.Clamp01(t);
            float e = Mathf.SmoothStep(0f, 1f, amount);
            for (int i = 0; i < leaves.Count; i++)
            {
                if (motion == Motion.Slide)
                {
                    leaves[i].localPosition = closedPos[i] + slideDir[i] * e;
                    leaves[i].localRotation = closedRot[i];
                }
                else
                {
                    leaves[i].localPosition = closedPos[i];
                    leaves[i].localRotation = closedRot[i] * Quaternion.Euler(0, side[i] * swingSign * swingAngle * e, 0);
                }
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.6f);
            var c = Application.isPlaying && ready ? transform.TransformPoint(centreLocal) : transform.position;
            Gizmos.DrawWireSphere(c, openDistance);
        }
    }
}
