using UnityEngine;

namespace LastBlock
{
    public static class WeaponSweep
    {
        // Check the entire shaft for obstruction, including the non-damaging
        // section of a spear. Also check the space between adjacent poses.
        public static bool Blocked(Vector3 chest,Vector3 oldHand,Vector3 hand,Vector3 oldTip,Vector3 tip,float radius)
        {
            if (CombatResolver.Occluded(chest,hand,1) || CombatResolver.Occluded(chest,oldHand,1)) return true;
            float travel=Mathf.Max(Vector3.Distance(oldHand,hand),Vector3.Distance(oldTip,tip));
            int steps=Mathf.Max(1,Mathf.CeilToInt(travel/Mathf.Max(.02f,radius)));
            for (int i=0;i<=steps;i++)
            {
                float t=(float)i/steps;
                if (Physics.CheckCapsule(Vector3.Lerp(oldHand,hand,t),Vector3.Lerp(oldTip,tip,t),
                    radius,1,QueryTriggerInteraction.Ignore)) return true;
            }
            return false;
        }
    }
}
