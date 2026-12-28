# Items and inventory

Namespaces: `JUTPS.ItemSystem` (`JUItem`, `JUHoldableItem`, `JUGeneralHoldableItem`, `ThrowableItem`), `JUTPS.InventorySystem` (`JUInventory`), `JUTPS.InventorySystem.UI` (`JUBackpack`, `InventoryUIManager`), `JUTPS.WeaponSystem` (`Weapon`, `MeleeWeapon`, `Granade`, `WeaponAimRotationCenter`, `Bullet`, `AmmoBox`), `JUTPS` (`Damager`), `JUTPS.PowerUps` (`HealthPowerUp`), `JUTPS.ArmorSystem` (`Armor`, `DamageableBody`). Scripts: `Scripts/Inventory System/`, `Scripts/Gameplay/Weapon Management/`, `Scripts/Armor System/`.

## The item model

A character only uses items that already exist inside its own hierarchy.

- **Holdable items** (guns, melee, throwables, flashlight) are children of the right or left **hand bone**. The inventory collects them in `HoldableItensRightHand` / `HoldableItensLeftHand`.
- **Body items** (armor, helmet, backpack) are children of a body bone or the root.
- `Unlocked` decides if the character owns it. Locked items stay hidden and cannot be equipped.
- Picking up an item in the world: the scene copy (same prefab, with physics, on layer `Item`) is matched to the character's copy by `ItemName` and `IsLeftHandItem`. Its data (ammo, quantity) is transferred, the character's copy is unlocked, and the scene copy is destroyed when empty.
- So "let the player pick up a new gun" = add that gun prefab to the player's hand (locked) + place the same prefab in the scene.

`JUInventory.SetupItems()` rebuilds the item arrays. Call it after adding or removing item objects from code.

## Item classes

`JUItem` (base): `ItemName`, `ItemFilterTag`, `ItemIcon`, `Unlocked`, `ItemQuantity`, `MaxItemQuantity`, `ItemSwitchID`, `CanUseItem`, inventory grid size `SlotWidth`, `SlotHeight`, `CanBeRotated`. Methods `UseItem()`, `AddItem()`, `RemoveItem()`.

`JUHoldableItem : JUItem`: `ItemWieldPositionID` (hand position index in the Weapon Aim Rotation Center), `IsLeftHandItem`, `HoldPose` (PistolTwoHands, PistolOneHand, Rifle, Free), `PushItemFrom` (Hips, Back), `OppositeHandPosition` (left hand IK target), `ItemModelInBody` (model shown on the body while not equipped), `ForceDualWielding` + `DualItemToWielding`, `SingleUseItem`, `ContinuousUseItem`, `TimeToUse`, `BlockFireMode`.

| Class | Component menu | Key fields |
|---|---|---|
| `Weapon` | `JU TPS/Weapon System/Weapon` | `BulletsPerMagazine`, `BulletsAmounts`, `TotalBullets`, `InfiniteAmmo`, `Fire_Rate`, `Precision`, `LossOfAccuracyPerShot`, `FireMode` (Auto, SemiAuto, BoltAction, Shotgun), `NumberOfShotgunBulletsPerShot`, `AimMode` (None, CameraApproach, Scope), `BulletPrefab`, `Shoot_Position`, `MuzzleFlashParticlePrefab`, recoil, audio, `OnShot`, `OnReload`. Methods `Shot()`, `Reload()` |
| `MeleeWeapon` | | `AttackAnimatorParameterName` (default `OneHandMeleeAttack`), `DamagerToEnable`, `EnableHealthLoss`, `MeleeWeaponHealth`, `DamagePerUse` |
| `ThrowableItem` | | `ThrowForce`, `ThrowUpForce`, `RotationForce`, `ActiveOnThrow`, `SecondsToDestroy`, `AnimationTriggerParameterName` (`Throw`). Grenade: `Granade` component |
| `JUGeneralHoldableItem` | `JU TPS/Item System/General Holdable Item` | `OnUseItem`, `OnStopUsingItem` events (flashlight, phone, tools) |
| `Armor : JUItem` | `JU TPS/Armor System/Armor` | `EnableArmorProtection`, `DamageMultiplier`, `EnableArmorHealth`, `Health`. Protection works through `DamageableBody`, which needs a ragdoll |
| `JUBackpack` | `JU TPS/Third Person System/Additionals/Backpack` | `ExtraColumns`, `ExtraRows` added to the inventory grid |

Pickups that are not items: `AmmoBox` (`AmmoCount`, `WeaponName`, `"AnyWeapon"` fits all), `HealthPowerUp` (`HealthToAdd`). Prefabs: `Demos/Demo Prefabs/Interactable/AmmoPowerUp.prefab`, `HealthPowerUp.prefab`.

Ready item prefabs (`Demos/Demo Prefabs/Items/`):
- `Weapons/Guns/`: `Benelli M4`, `P226`, `P226 Dual`, `RPG Launcher`, `SNIPER M82`, `UMP` (all locked by default).
- `Melee Weapons/`: `BaseballBat`, `Katana`.
- `Throwable/`: `Granade`.
- `Armor/`: `Chest Armor`, `Complete Armor`, `Foot Armor`, `Helmet Armor`, `Leg Armor`, `Military Helmet`.
- `General/`: `Backpack`, `FlashLight`.
- Bullets: `Weapons/Projectiles/` (`Bullet`, `Bullet Heavy`, `Bullet Shotgun`, `Rocket Bullet`) and `Prefabs/Game/Projectile/Bullet.prefab`.

## Weapon Aim Rotation Center

Child `Item Wield Rotation Center` with `WeaponAimRotationCenter`, assigned to `JUCharacterController.PivotItemRotation`. It rotates with the aim and holds hand position references. Quick setup creates them in this order, and `ItemWieldPositionID` indexes them:

| ID | Reference |
|---|---|
| 0 | Small Weapon Position Reference (pistols, one-handed melee) |
| 1 | Big Weapon Position Reference (rifles, shotguns) |
| 2 | Flash Light |
| 3 | Left Hand Small Weapon Position |
| 4 | Small Gun Prevent Cliping |
| 5 | Big Gun Prevent Clipping |

A profile saved after "Read Settings From Character" carries the tuned center; `JUAimRotationCenterUtility.Rebuild` restores it on other characters.

## Workflows

**Give the player a weapon (editor).**
1. Wizard, tab Item Loader: drop the weapon prefabs, then `Load Items Into Character`. Or from code: `JUItemProfileUtility.InstantiateItemOnCharacter(character, prefab, warnings)` (hand chosen from `IsLeftHandItem`, calls `SetupItems`). This puts the item in the hand without a grip pose, so align it (step 4) every time.
2. Set `Unlocked = true` if the player starts with it; leave it locked if it must be picked up.
3. Optional: `JUCharacterController.ItemToEquipOnStart` = index in `HoldableItensRightHand` (-1 = bare hands; a locked index falls to the next unlocked item).
4. Align the grip. Demo items (P226, UMP, M82, Benelli M4, Rocket Launcher, Katana, Baseball Bat, Granade, Flash Light): `JUBatchCharacterSetup.AlignItemToHand(character, item)` copies it from the demo character. Any other item: wizard tab Item Alignment (Adjust one item, or Edit Right/Left Hand Items to move all together), then Save in Profile so other characters reuse the pose. There is also `Window > JUTPS Tools > Item Alignment Tool`.

**Same items on many characters.** Set the items up once, then a profile with Read Items From Character (or Read Settings From Character), then Item Loader on each, or the batch template (it loads profile items on every character).

**Pickup in the world.** Place the same prefab in the scene, keep its collider and rigidbody, put it on layer `Item`. The player's `JUInventory` needs `EnablePickup`, `ItemLayer` including `Item`, and the matching locked item on the character. `PickUpMode`: LocalSphereChecker (`CheckerRadius`), CameraRaycasting, CameraBoxCasting. `HoldTimeToPickUp`, `AutoEquipPickedUpItems`.

**New item from a model.** Use the Item Setup Wizard (next section). It adds the scripts, collider, rigidbody and points, starting from the values of a demo item. Then give the item a unique `ItemName`, add it to the character and align it in the hand.

## Item Setup Wizard

Menu `Window > JUTPS Tools > Item Setup Wizard`. Top fields: **Item** (scene object or open prefab) and **Profile** (`Assets > Create > JU TPS > Item Setup Profile`).

| Tab | Footer button | What it does |
|---|---|---|
| Item Setup | `Setup Item` / `Apply Profile To Item` | Item type, presets, model forward axis, positions, scripts and variables |
| IK Positions | `Save in Profile` | Moves the shooting position, left hand, bullet shell, magazine hand, slide hand, damager and trail points in the Scene view |
| Reload Animation | `Add Reload Animation` | Hand positions, timing and preview of the reload |
| Batch Setup | `Set Up N Item(s)` | Drop models, item prefabs or folders. Creates one prefab per model in the output folder |

Presets read the values of the demo items: Pistol, SMG, Shotgun, Sniper, Launcher, Katana, Bat, Grenade, Flashlight, Helmet.

Item types (`JUItemType`): `Weapon`, `MeleeWeapon`, `Throwable`, `Grenade`, `GeneralHoldable`, `Armor`, `Item`. A profile only applies to an item of the same type.

**Model Forward Axis** is the axis of the model that points to the muzzle or the blade tip. The wizard turns the model so it becomes +Z. If the gun shoots sideways, this is what is wrong.

From code (`JUTPSEditor`), one item in the scene:

```csharp
JUItemSetupProfile profile = ScriptableObject.CreateInstance<JUItemSetupProfile>();
profile.ResetToDefaults();

int presetIndex = Array.IndexOf(JUItemPresets.Names, "Katana");
JUItemSetupUtility.ApplyPreset(profile, presetIndex);

JUProfileReport report = new JUProfileReport();
GameObject item = JUItemSetupUtility.ApplyModelForwardAxis(model, JUModelForwardAxis.PositiveY, report.Warnings);
report.Warnings.AddRange(JUItemSetupUtility.SetupItem(item, profile, isRemovingDisabledScripts: false).Warnings);
```

Many models at once, saved as prefabs (`models` is a `List<GameObject>` of assets and the folder must exist):

```csharp
JUProfileReport report = JUItemBatchUtility.ProcessItems(models, profile, "Assets/My Game/Weapons", JUModelForwardAxis.PositiveZ, JUExistingPrefabAction.Skip, isRemovingDisabledScripts: false);
```

- `JUExistingPrefabAction`: `Update`, `Skip`, `CreateCopy`. An item prefab in the list is always updated in place, and that has no undo. Say so before running it on existing prefabs.
- `ApplyModelForwardAxis` turns the model every time it runs, and may return a new root. Use it once, and keep the returned object.
- `JUItemSetupUtility.CaptureItem(item, profile, includeItemPoints)` reads a finished item into a profile.

## Reload animation

Two components work together:

- `JUWeaponReloadAnimation` on the gun (`JU TPS/Weapon System/Weapon Reload Animation`): `Magazine`, `MagazineHandPosition`, `Slide`, `SlideHandPosition`, `DropMagazineTime`, `TakeNewMagazineTime`, `EnablePullSlideOnReload`. The magazine and the slide must be separate meshes.
- `JUCharacterReloadIK` on the character (`JU TPS/Third Person System/Additionals/Character Reload IK`): moves the hand to the magazine and the slide. **No wizard adds it**, and the demo character prefabs do not have it: only the characters in the `ThirdPerson Shooter Demo` scene do.

The Item Setup Wizard finds the magazine and the slide by mesh name; `MagazinePath` and `SlidePath` in the profile force a child path.

## Sword trail

`JUSwordTrail` (`JU TPS/FX/JU Sword Trail`) goes on a child of the melee weapon's `Damager` object, so it only shows during the attack. `LocalStartPoint` and `LocalEndPoint` are the two ends of the blade, `TrailMaterial` is required, `Lifetime` is the trail length in seconds. The wizard creates it on `MeleeWeapon` items when the script is enabled in the profile. Textures: `Window > JUTPS Tools > Sword Trail Texture Generator`.

## Runtime API

On `JUCharacterController` (`JUTPS`): `SwitchToItem(id, rightHand)`, `SwitchToNextItem()`, `SwitchToPreviousItem()`, `SwitchToItemInSequentialSlot(slot)`, `UseEquipedItem()`, `_ReloadWeaponRightHandWeapon()`, `IsItemEquiped`, `RightHandWeapon`, `HoldableItemInUseRightHand`, `Inventory`.

On `JUInventory`: `EquipItem`, `UnequipItem` and `DropItem` (all take the global ID or the item name), `SetItemQuantity(name, quantity)`, `AddHoldableItem(prefab, localPosition, localRotation)`, `GetItem(name)` (item name or GameObject name), `GetItem(globalID)`, `HasSpaceForItem(item)`, `PickUp()`, `SetSequentialSlotItem(slot, item)`, `RefreshInBodyItemVisibility()`. Events `OnPickUpItem`, `OnPickUpBlockedInventoryFull`, `OnSwitchItem`, `OnEquipItem`, `OnUnequipItem`, `OnDropItem` (receives the item created in the world). Grid capacity: `EnableInventoryCapacityLimit`, `InventoryColumns`, `InventoryRows`.

Unlock and equip an item by script:
```csharp
playerCharacter.Inventory.SetItemQuantity("UMP", 1);
playerCharacter.Inventory.EquipItem("UMP");
```

With the JU inventory grid full, the inventory screen drops the unlocked item on the ground.

`AddHoldableItem` is for Play Mode, after the first frame. The prefab has no grip pose, so pass the pose of an aligned copy.

The inventory screen and slots come with the HUD prefab (`InventoryUIManager`, `InventorySlotUI`, `Prefabs/Game/Inventory/Inventory Slot.prefab`).

## Reload mode and ammo items

- `JUGameManager.KeepMagazineBulletsOnReload`: off (default) loses the bullets left in the magazine, on keeps them. `Weapon.ReloadMode` overrides it: `UseGameManager`, `KeepBullets` (shotguns, revolvers), `LoseBullets`.
- Ammo in the inventory: add an ammo `JUItem` (`Demos/Demo Prefabs/Items/Ammo`) under a body bone of the character, and write its `ItemName` in `Weapon.AmmoItemName`. Weapons can share it. Without that item on the character, the weapon uses its own `TotalBullets`.
- An ammo `JUItem` has `CanUseItem` off and `DropEntireStack` on.
- The quantity of the item wins over `TotalBullets` at the start. After that, both can be changed by script.
- Save it with `JUSaveLoadInventoryItem`.
- Example: `Demos/Demo Scenes/Ammo Items Demo`.

## Using another inventory system

Never remove `JUInventory` from the character: it holds the weapons and the armor. Subclass `JUInventoryBridge` (`JUTPS.InventorySystem`) and add it to the character:

- Required: `GetQuantity(itemID)`, `AddItem(itemID, quantity)` (returns how many were accepted) and `RemoveItem(itemID, quantity)`.
- Call `Refresh()` every time the external inventory changes.
- The ID is the `ItemName`. Override `GetItemID(item)` for other IDs, and return `null` for items the JU Inventory keeps controlling.
- `AmmoItemName` on the character's weapon is the ID of its ammo in the external inventory.
- `DropWorldItem(itemPrefab, quantity)` drops items that are not on the character, like ammo and potions.
- The external UI calls `EquipItem`, `UnequipItem`, `DropItem`, `IsEquipped` and `IsOnCharacter` of the bridge.
- The external inventory wins from the first frame, so an empty one locks every item of the character.
- Do not use the JU Save Load item components on the same character.

Example to copy: `Demos/Demo Scenes/External Inventory Demo/Scripts/SampleInventoryBridge.cs`.

## Common failures

| Symptom | Cause |
|---|---|
| The item cannot be picked up | The character has no copy with the same `ItemName` and hand, the scene item is not on layer `Item`, or it has no collider |
| The item never appears in the hand | `Unlocked` is off, or `SetupItems()` did not run after adding it |
| With a `JUInventoryBridge`, nothing can be picked up | `AddItem` returns 0, or the external inventory does not know the `ItemName` |
| Picking up one weapon unlocks another | Two items share the same `ItemName` |
| The gun shoots sideways or from the wrong place | Not aligned in the hand, wrong Model Forward Axis, or `Shoot_Position` is not at the muzzle |
| The melee weapon deals no damage | `DamagerToEnable` empty, or the target's tag is not in the damager's `TagsToDamage` |
| The left hand floats | `OppositeHandPosition` empty or badly placed: IK Positions tab |
| The left hand ignores the magazine | `JUCharacterReloadIK` is not on the character |
