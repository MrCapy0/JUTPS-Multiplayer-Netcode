namespace JUTPS.ItemSystem
{
    public struct JUItemInput
    {
        // False while dead, rolling, driving, reloading, switching items or with the controls blocked.
        public bool CanUse;

        public bool IsUsePressed;
        public bool IsUseTriggered;
        public bool IsUseReleased;

        public bool IsAimPressed;
        public bool IsAimTriggered;

        public bool IsReloadTriggered;
    }
}
