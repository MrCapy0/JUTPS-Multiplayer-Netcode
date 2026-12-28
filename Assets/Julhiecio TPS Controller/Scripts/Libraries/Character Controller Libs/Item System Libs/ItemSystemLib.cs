using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

using JUTPS.WeaponSystem;
using JUTPS.CameraSystems;
using JUTPS.FPSAnimation;

using JUTPSEditor.JUHeader;

namespace JUTPS.ItemSystem
{
	public class JUHoldableItem : JUItem
	{
		[JUHeader("Use Setting")]
		public bool SingleUseItem;
		public bool ContinuousUseItem;

		public bool BlockFireMode = false;
		public GameObject ItemModelInBody;

		public float TimeToUse;
		public float CurrentTimeToUse { get; protected set; }
		public bool IsUsingItem = false;

		[JUHeader("Wielding")]
		public int ItemWieldPositionID;
		public bool IsLeftHandItem;
		public bool ForceDualWielding = false;
		public JUHoldableItem DualItemToWielding;

		public ItemHoldingPose HoldPose;
		public ItemSwitchPosition PushItemFrom;
		public int GetWieldingPoseIndex() { return (int)HoldPose; }


		[JUHeader("IK Settings")]
		public Transform OppositeHandPosition;

		[JUHeader("Hand Poses")]
		public JUHandPose RightHandPose;
		public JUHandPose LeftHandPose;

		[JUHeader("First Person")]
		public JUFPSAnimationSet FPSAnimations;

		public GameObject Owner { get; private set; }
		public JUCharacterController TPSOwner { get; private set; }
		public IWeaponHolder WeaponHolder { get; private set; }
		public WeaponAimRotationCenter WeaponRotationCenter { get; private set; }

		public JUCameraController CamPivot
		{
			get => TPSOwner != null ? TPSOwner.MyPivotCamera : null;
		}

		public enum ItemSwitchPosition { Hips, Back }
		public enum ItemHoldingPose { PistolTwoHands, PistolOneHand, Rifle, Free }

		protected virtual void Start()
		{
			RefreshItemDependencies();
			CurrentTimeToUse = TimeToUse;
		}
		private void Awake()
		{
			RefreshItemDependencies();
		}
		public void RefreshItemDependencies()
		{
			if (Owner == null || TPSOwner == null)
			{
				if (transform.GetComponentInParent<JUCharacterController>() != null)
				{
					Owner = transform.GetComponentInParent<JUCharacterController>().gameObject;
					TPSOwner = Owner.GetComponent<JUCharacterController>();
					WeaponHolder = TPSOwner;

					if (TPSOwner.anim.GetBoneTransform(HumanBodyBones.LeftHand) == null)
					{
						if (IsInvoking(nameof(RefreshItemDependencies)) == false) { Invoke(nameof(RefreshItemDependencies), 0.1f); }
						return;
					}

					IsLeftHandItem = (TPSOwner.anim.GetBoneTransform(HumanBodyBones.LeftHand).transform == transform.parent) ? true : false;

					WeaponRotationCenter = TPSOwner != null ? TPSOwner.PivotItemRotation.GetComponent<WeaponAimRotationCenter>() : null;
				}
				else
				{
					WeaponHolder = transform.GetComponentInParent<IWeaponHolder>();
					Owner = WeaponHolder != null ? WeaponHolder.gameObject : null;
					WeaponRotationCenter = Owner != null ? Owner.GetComponentInChildren<WeaponAimRotationCenter>() : null;
				}
			}
		}
		public virtual void Update()
		{
			if (CanUseItem == false)
			{
				CurrentTimeToUse += Time.deltaTime;
				if (CurrentTimeToUse >= TimeToUse)
				{
					CanUseItem = true;
					CurrentTimeToUse = 0;
				}
			}
		}
		public override void UseItem()
		{
			IsUsingItem = true;
			CanUseItem = false;

			if (SingleUseItem)
			{
				ItemQuantity = 0;
			}
		}

		// Called every frame while the item is in hand. Return true to replace the default use of the item.
		public virtual bool HandleCharacterInput(JUItemInput itemInput)
		{
			return false;
		}

		public virtual void StopUseItem()
		{
			IsUsingItem = false;
			if (SingleUseItem)
			{
				if (SingleUseItem)
				{
					ItemQuantity = 0;
				}
			}
		}
		public virtual void StopUseItemDelayed(float delay)
		{
			if (IsInvoking("StopUseItem")) { CancelInvoke("StopUseItem"); return; }

			Invoke("StopUseItem", delay);
		}

	}
	public class JUGeneralHoldableItem : JUHoldableItem
	{
		public bool DisableCharacterFireModeOnStopUsing;
		public UnityEvent OnUseItem;
		public UnityEvent OnStopUsingItem;
		protected bool OnUseItemEventCalled, OnStopUseItemEventCalled;


		public override void UseItem()
		{
			if (CanUseItem == false) return;
			if (OnUseItemEventCalled == false)
			{
				OnUseItem.Invoke();
				OnStopUseItemEventCalled = false;
				OnUseItemEventCalled = true;
			}

			base.UseItem();

		}
		public override void StopUseItem()
		{
			base.StopUseItem();
			if (OnStopUseItemEventCalled == false)
			{
				if (DisableCharacterFireModeOnStopUsing == true && TPSOwner != null)
				{
					TPSOwner.FiringMode = false;
				}
				OnStopUsingItem.Invoke();
				OnUseItemEventCalled = false;
				OnStopUseItemEventCalled = true;
			}
		}

	}
}
