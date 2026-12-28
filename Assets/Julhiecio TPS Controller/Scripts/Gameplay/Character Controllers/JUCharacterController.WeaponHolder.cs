using JUTPS.WeaponSystem;

namespace JUTPS
{
    public partial class JUCharacterController : IWeaponHolder
    {
        public void CameraRecoil(float force)
        {
            if (MyPivotCamera != null) MyPivotCamera.RecoilReaction(force);
        }
    }
}
