using UnityEngine;

namespace AgroPack
{
    // Slats disappear into the drum as the bottom rail rises.
    [DisallowMultipleComponent]
    public sealed class RollerShutter : MonoBehaviour
    {
        public Vector3 closedPosition;
        public Vector3 travel;
        [SerializeField] Renderer[] panels;
        [SerializeField] Collider[] blockers;
        [SerializeField] float[] panelLimits;
        [SerializeField] float[] blockerLimits;
        float last = float.NaN;

        public void SetOpen(float fraction)
        {
            transform.localPosition = closedPosition + travel * Mathf.Clamp01(fraction);
            Refresh();
        }

        void LateUpdate() => Refresh();

        void Refresh()
        {
            if (travel.sqrMagnitude < 1e-10f || panels == null) return;
            float fraction = Vector3.Dot(transform.localPosition - closedPosition, travel) / travel.sqrMagnitude;
            if (last == fraction) return;
            last = fraction;
            for (int i = 0; i < panels.Length; i++)
                if (panels[i]) panels[i].enabled = fraction < panelLimits[i];
            for (int i = 0; i < blockers.Length; i++)
                if (blockers[i]) blockers[i].enabled = fraction < blockerLimits[i];
        }

#if UNITY_EDITOR
        public void Configure(float height)
        {
            closedPosition = transform.localPosition;
            travel = transform.parent.InverseTransformVector(Vector3.up * height);
            panels = GetComponentsInChildren<Renderer>(true);
            blockers = GetComponentsInChildren<Collider>(true);
            float Limit(Bounds bounds) => Mathf.Clamp01(1 - (bounds.center.y - transform.position.y) / height);
            panelLimits = System.Array.ConvertAll(panels, r => Limit(r.bounds));
            blockerLimits = new float[blockers.Length];
            for (int i = 0; i < blockers.Length; i++)
            {
                float closest = float.PositiveInfinity;
                for (int j = 0; j < panels.Length; j++)
                {
                    if (!panels[j].name.StartsWith("COL_ShutterSlat")) continue;
                    float gap = Mathf.Abs(blockers[i].bounds.center.y - panels[j].bounds.center.y);
                    if (gap >= closest) continue;
                    closest = gap;
                    blockerLimits[i] = panelLimits[j];
                }
            }
        }
#endif
    }
}
