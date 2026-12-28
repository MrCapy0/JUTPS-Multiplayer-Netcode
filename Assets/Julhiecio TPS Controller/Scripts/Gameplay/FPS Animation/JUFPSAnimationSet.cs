using System.Collections.Generic;
using UnityEngine;

namespace JUTPS.FPSAnimation
{
    [CreateAssetMenu(fileName = "FPS Animation Set", menuName = "JU TPS/FPS Animation/Animation Set")]
    public class JUFPSAnimationSet : ScriptableObject
    {
        public JUFPSAnimation Idle;
        public JUFPSAnimation Run;
        public JUFPSAnimation Equip;
        // The attacks play in this order when the player keeps attacking.
        public List<JUFPSAnimation> Attacks = new List<JUFPSAnimation>();
        // Replaces this set when there is an item in the left hand too.
        public JUFPSAnimationSet DualWieldSet;

        public JUFPSAnimationSet GetSet(bool isDualWielding)
        {
            return isDualWielding && DualWieldSet ? DualWieldSet : this;
        }
    }
}
