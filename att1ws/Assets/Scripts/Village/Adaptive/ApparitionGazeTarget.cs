using UnityEngine;

namespace Ashgrove.Adaptive
{
    /// <summary>
    /// Marker placed on apparitions and the Drowned killer so GazeGlitchAdapter
    /// can track whether the player is staring directly at them.
    /// </summary>
    public class ApparitionGazeTarget : MonoBehaviour
    {
        [Tooltip("True for static apparitions (RoadFigure, AlleyFigure, GraveFigure) that lunge and vanish on peak gaze.")]
        public bool isStaticApparition = true;
        public Transform headPoint;

        public Vector3 InitialPosition { get; private set; }

        private void Awake()
        {
            InitialPosition = transform.position;
            if (headPoint == null)
            {
                Transform h = transform.Find("Head");
                headPoint = h != null ? h : transform;
            }
        }

        public Vector3 GetLookTargetPosition()
        {
            if (headPoint != null && headPoint != transform)
                return headPoint.position;
            return transform.position + Vector3.up * 1.65f;
        }
    }
}
