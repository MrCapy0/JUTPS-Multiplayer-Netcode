
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;

namespace JUTPS.UI
{
    [RequireComponent(typeof(RawImage))]
    [AddComponentMenu("JU TPS/UI/JU Character Preview UI")]
    // Needs to run after the animator and before the FPS animation, the preview shows the arms without the first person pose.
    [DefaultExecutionOrder(-60)]
    public class JUUICharacterPreview : MonoBehaviour, IBeginDragHandler, IDragHandler
    {
        public string PlayerTag = "Player";
        public int CharacterLayer = 30;

        public Vector3 CameraOffset = new Vector3(0, 0.8f, 3);
        public float CameraFieldOfView = 30;
        public float CameraDistance = 5;
        public int AntiAliasing = 1;

        public float RotationSensitivity = 0.5f;
        public float RotationSmoothness = 12;
        public bool InvertRotation;

        public RawImage Background;
        public float BackgroundRotationIntensity = 1;

        private RawImage rawImage;
        private RenderTexture renderTexture;
        private Camera previewCamera;
        private Transform player;
        private Animator playerAnimator;
        private Renderer[] characterRenderers = new Renderer[0];
        private readonly List<Renderer> hiddenRenderers = new List<Renderer>();
        private bool hasPhysicsStep;
        private Vector2 targetRotation;
        private Vector2 currentRotation;
        private Vector2 dragStart;
        private Vector2 rotationStart;
        public bool isDragging;


        
        private void Start()
        {
            rawImage = GetComponent<RawImage>();
            player = GameObject.FindGameObjectWithTag(PlayerTag)?.transform;

            if (player == null)
            {
                enabled = false;
                return;
            }

            playerAnimator = player.GetComponent<Animator>();

            ConfigureCharacterLayer();
            SetSkinningPerRender(true);
            CreateRenderTexture();
            CreatePreviewCamera();

            Vector3 angles = player.eulerAngles;
            targetRotation = currentRotation = new Vector2(angles.y, 0);
        }

        private void ConfigureCharacterLayer()
        {
            characterRenderers = player.GetComponentsInChildren<Renderer>(true);

            foreach (Renderer renderer in characterRenderers)
                renderer.gameObject.layer = CharacterLayer;
        }

        // The skinned meshes only follow the bones once per frame by default, the preview and the game show different poses.
        private void SetSkinningPerRender(bool useSkinningPerRender)
        {
            foreach (Renderer renderer in characterRenderers)
            {
                if (renderer is SkinnedMeshRenderer skinnedMesh && skinnedMesh)
                {
                    skinnedMesh.forceMatrixRecalculationPerRender = useSkinningPerRender;
                }
            }
        }

        private void CreateRenderTexture()
        {
            Canvas.ForceUpdateCanvases();

            RectTransform rect = rawImage.rectTransform;

            int textureWidth = Mathf.Max(1, Mathf.RoundToInt(rect.rect.width * GetCanvasScale()));
            int textureHeight = Mathf.Max(1, Mathf.RoundToInt(rect.rect.height * GetCanvasScale()));

            renderTexture = new RenderTexture(textureWidth, textureHeight, 24, RenderTextureFormat.ARGB32)
            {
                name = "JU Character Preview",
                antiAliasing = AntiAliasing,
                useMipMap = false,
                autoGenerateMips = false
            };

            renderTexture.Create();
            rawImage.texture = renderTexture;
        }

        private float GetCanvasScale()
        {
            Canvas canvas = rawImage.canvas;
            return canvas != null ? canvas.scaleFactor : 1;
        }

        private void CreatePreviewCamera()
        {
            GameObject cameraObject = new GameObject("JU Character Preview Camera");
            cameraObject.transform.SetParent(transform, false);

            previewCamera = cameraObject.AddComponent<Camera>();
            previewCamera.enabled = false;
            previewCamera.clearFlags = CameraClearFlags.SolidColor;
            previewCamera.backgroundColor = new Color(0, 0, 0, 0);
            previewCamera.cullingMask = 1 << CharacterLayer;
            previewCamera.targetTexture = renderTexture;
            previewCamera.fieldOfView = CameraFieldOfView;
            previewCamera.nearClipPlane = 0.01f;
            previewCamera.farClipPlane = 100;
            previewCamera.allowHDR = false;
            previewCamera.allowMSAA = false;

            previewCamera.transform.position = player.position + CameraOffset;
            previewCamera.transform.LookAt(player.position + Vector3.up * CameraOffset.y);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            isDragging = true;
            dragStart = eventData.position;
            rotationStart = targetRotation;
        }

        public void OnDrag(PointerEventData eventData)
        {
            float direction = InvertRotation ? 1 : -1;
            targetRotation.x = rotationStart.x + (eventData.position.x - dragStart.x) * RotationSensitivity * direction;
        }

        private void OnEnable()
        {
            SetSkinningPerRender(true);
        }

        private void FixedUpdate()
        {
            hasPhysicsStep = true;
        }

        private void LateUpdate()
        {
            if (player == null || previewCamera == null)
                return;

            currentRotation.x = Mathf.Lerp(currentRotation.x, targetRotation.x, Time.deltaTime * RotationSmoothness);

            Quaternion rotation = Quaternion.Euler(0, currentRotation.x, 0);
            Vector3 offset = rotation * CameraOffset.normalized * CameraDistance;

            Vector3 targetPosition = player.position + offset;
            previewCamera.transform.position = targetPosition;
            previewCamera.transform.LookAt(player.position + Vector3.up * CameraOffset.y);

            RenderPreview();

            // Background movement
            if (Background == null) return;
            Vector2 backgroundMovement = new Vector2(currentRotation.x / Screen.width, 0);
            Background.uvRect = new Rect(backgroundMovement * BackgroundRotationIntensity, new Vector2(1,1));
        }

        private void RenderPreview()
        {
            // With Animate Physics the bones keep the first person pose until the next physics step.
            bool isPoseUpdated = !playerAnimator || playerAnimator.updateMode != AnimatorUpdateMode.Fixed || hasPhysicsStep;
            hasPhysicsStep = false;
            if (!isPoseUpdated) return;

            ShowHiddenRenderers();
            previewCamera.Render();
            RestoreHiddenRenderers();
        }

        // The first person hides parts of the body and keeps only their shadows.
        private void ShowHiddenRenderers()
        {
            hiddenRenderers.Clear();

            foreach (Renderer renderer in characterRenderers)
            {
                if (!renderer || renderer.shadowCastingMode != ShadowCastingMode.ShadowsOnly) continue;

                renderer.shadowCastingMode = ShadowCastingMode.On;
                hiddenRenderers.Add(renderer);
            }
        }

        private void RestoreHiddenRenderers()
        {
            foreach (Renderer renderer in hiddenRenderers)
            {
                renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
        }

        private void OnDisable()
        {
            isDragging = false;
            SetSkinningPerRender(false);
        }

        private void OnDestroy()
        {
            if (rawImage != null && rawImage.texture == renderTexture)
                rawImage.texture = null;

            if (previewCamera != null)
                Destroy(previewCamera.gameObject);

            if (renderTexture != null)
            {
                renderTexture.Release();
                Destroy(renderTexture);
            }
        }
    }
}
