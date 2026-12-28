namespace JU
{
    public interface IControllable
    {
        // Player input reading only. Inputs sent by code keep working.
        bool EnableControls { get; set; }

        void DisableControlsAndResetInputs();
    }
}
