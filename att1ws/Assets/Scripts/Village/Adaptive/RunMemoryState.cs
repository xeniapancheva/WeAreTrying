using UnityEngine;

namespace Ashgrove.Adaptive
{
    /// <summary>
    /// Persistent session memory surviving Village scene reloads after player death.
    /// Powers Mechanic 6 ("Stubbornness of the Victim": death memory + DDA).
    /// </summary>
    public static class RunMemoryState
    {
        public static int DeathCount { get; private set; }
        public static bool HasRecordedDeath { get; private set; }
        public static VillageZone LastDeathZone { get; private set; } = VillageZone.Square;
        public static Vector3 LastDeathPosition { get; private set; } = new Vector3(0f, 0.05f, -12f);

        public static void RecordDeath(VillageZone zone, Vector3 position)
        {
            DeathCount++;
            HasRecordedDeath = true;
            LastDeathZone = zone;
            LastDeathPosition = position;
        }

        public static void ResetSession()
        {
            DeathCount = 0;
            HasRecordedDeath = false;
            LastDeathZone = VillageZone.Square;
            LastDeathPosition = new Vector3(0f, 0.05f, -12f);
        }

        public static void DebugSetState(int deaths, VillageZone zone)
        {
            DeathCount = Mathf.Max(0, deaths);
            HasRecordedDeath = DeathCount > 0;
            LastDeathZone = zone;
        }
    }
}
