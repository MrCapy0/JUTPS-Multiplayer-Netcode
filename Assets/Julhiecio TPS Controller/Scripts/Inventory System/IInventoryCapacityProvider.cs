using JUTPS.ItemSystem;

namespace JUTPS.InventorySystem
{
    public interface IInventoryCapacityProvider
    {
        bool HasSpaceFor(JUItem item);
    }
}
