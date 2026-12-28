#if UNITY_EDITOR

using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

namespace JUTPS.Utilities
{
    [AddComponentMenu("JU TPS/Tools/Icon Generator")]
    public partial class JUIconGenerator : MonoBehaviour
    {
        public Vector2 Resolution = new Vector2(256, 256);
        public RenderModes RenderType;
        public Color VectorColor = Color.white;
        public bool IsolateObject = true;
        public bool RenderGizmos = false;
        public enum RenderModes { NormalGraphic, VertexLit, ColorVector };

        public bool UseOutline = false;
        public Color OutlineColor = Color.white;

        // Pixels in an icon with 256 of height, grows together with the resolution.
        [Range(1, 16)] public int OutlineThickness = 3;

        [Range(0, 30)] public float Distance = 1.2f;
        public Vector3 CenterOffset;
        [HideInInspector] public Quaternion CameraRotation = Quaternion.identity;
        public bool LockZAxisRotation = true;

        public LayerMask ViewLayer;
        public float FieldOfView = 40;
        public float RenderDistance = 1.5f;
        public CameraViewMode Projection = CameraViewMode.Perspective;
        public enum CameraViewMode { Perspective, Orthographic }
        public string PathToSave = "/Julhiecio TPS Controller/Textures/Generated Icons/";

        [System.NonSerialized] public Camera cam;
        [System.NonSerialized] public RenderTexture currentrendertexture;

        private const int MaxCaptureSize = 4096;
        private const float FramePadding = 0.05f;
        private const float OutlineReferenceHeight = 256;
        private const float MaxOutlinePixels = 128;

        // Rendered larger than the icon to smooth the edges.
        private RenderTexture CaptureTexture;
        private Material IconMaterial;
        private Material SolidColorMaterial;
        private Renderer[] MesheRenderers = new Renderer[0];
        private List<Material[]> PreviousMeshMaterials = new List<Material[]>();
        private List<Renderer> HiddenRenderers = new List<Renderer>();
        private List<Terrain> HiddenTerrains = new List<Terrain>();

        private float HalfViewAngle => FieldOfView * 0.5f * Mathf.Deg2Rad;
        public Vector3 ViewCenter => transform.position + CenterOffset;
        public Vector3 CameraPosition => ViewCenter - ViewRotation * Vector3.forward * Distance;

        public Vector2Int IconSize => new Vector2Int(Mathf.Clamp((int)Resolution.x, 1, SystemInfo.maxTextureSize), Mathf.Clamp((int)Resolution.y, 1, SystemInfo.maxTextureSize));

        // Size of the icon area in the scene, at the center of the view.
        public Vector2 ViewSize
        {
            get
            {
                float viewHeight = Distance * 2;

                if (Projection == CameraViewMode.Perspective)
                {
                    viewHeight *= Mathf.Tan(HalfViewAngle);
                }

                return new Vector2(viewHeight * IconSize.x / IconSize.y, viewHeight);
            }
        }

        public Quaternion ViewRotation
        {
            get
            {
                Vector3 eulerAngles = CameraRotation.normalized.eulerAngles;

                if (LockZAxisRotation)
                {
                    eulerAngles.z = 0;
                }

                return Quaternion.Euler(eulerAngles);
            }
        }

        #region RENDERING
        public void CreateRenderDependencies()
        {
            Vector2Int iconSize = IconSize;
            int captureScale = Mathf.Clamp(MaxCaptureSize / Mathf.Max(iconSize.x, iconSize.y), 1, 4);

            currentrendertexture = GetResizedTexture(currentrendertexture, iconSize.x, iconSize.y);
            CaptureTexture = GetResizedTexture(CaptureTexture, iconSize.x * captureScale, iconSize.y * captureScale);

            if (IconMaterial == null)
            {
                IconMaterial = new Material(Shader.Find("Hidden/JU TPS/Icon Generator")) { hideFlags = HideFlags.HideAndDontSave };
            }

            if (cam == null)
            {
                cam = EditorUtility.CreateGameObjectWithHideFlags("IconGeneratorCameraPreview", HideFlags.HideAndDontSave, typeof(Camera)).GetComponent<Camera>();
                cam.enabled = false;
                cam.allowHDR = false;
                cam.nearClipPlane = 0.01f;
                cam.clearFlags = CameraClearFlags.Color;
                cam.backgroundColor = Color.clear;
            }
        }

        private static RenderTexture GetResizedTexture(RenderTexture renderTexture, int width, int height)
        {
            if (renderTexture != null && renderTexture.width == width && renderTexture.height == height) return renderTexture;

            DestroyImmediate(renderTexture);
            return new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.HideAndDontSave };
        }

        public void RenderIcon()
        {
            CaptureObject();
            DrawIcon();
        }

        public void CaptureObject()
        {
            CreateRenderDependencies();
            MesheRenderers = GetComponentsInChildren<Renderer>();

            UpdateCameraSettings();

            try
            {
                if (IsolateObject)
                {
                    HideOtherObjects();
                }

                if (RenderType == RenderModes.ColorVector)
                {
                    SetRenderersMaterialsToSolidColor();
                }

                cam.targetTexture = CaptureTexture;
                cam.Render();
            }
            finally
            {
                cam.targetTexture = null;
                SetRenderersMaterialsToOriginalColors();
                ShowOtherObjects();
            }
        }

        public void DrawIcon()
        {
            CreateRenderDependencies();

            RenderTexture previousRenderTexture = RenderTexture.active;

            IconMaterial.SetFloat("_CaptureScale", CaptureTexture.width / currentrendertexture.width);

            if (UseOutline)
            {
                IconMaterial.SetColor("_OutlineColor", OutlineColor);
                IconMaterial.SetFloat("_OutlineThickness", Mathf.Min(OutlineThickness * currentrendertexture.height / OutlineReferenceHeight, MaxOutlinePixels));

                RenderTexture smoothTexture = RenderTexture.GetTemporary(currentrendertexture.width, currentrendertexture.height, 0, RenderTextureFormat.ARGB32);
                RenderTexture distanceTexture = RenderTexture.GetTemporary(currentrendertexture.width, currentrendertexture.height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);

                Graphics.Blit(CaptureTexture, smoothTexture, IconMaterial, 0);
                Graphics.Blit(smoothTexture, distanceTexture, IconMaterial, 1);

                IconMaterial.SetTexture("_DistanceTex", distanceTexture);
                Graphics.Blit(smoothTexture, currentrendertexture, IconMaterial, 2);

                RenderTexture.ReleaseTemporary(smoothTexture);
                RenderTexture.ReleaseTemporary(distanceTexture);
            }
            else
            {
                Graphics.Blit(CaptureTexture, currentrendertexture, IconMaterial, 0);
            }

            RenderTexture.active = previousRenderTexture;
        }

        private void UpdateCameraSettings()
        {
            if (ViewLayer == 0)
            {
                ViewLayer = GetRenderersLayers();
            }

            Bounds bounds = GetRenderersBounds();
            float cameraDistance = Distance;

            // The distance only changes the size in orthographic, so the camera moves back to not cut the object.
            if (Projection == CameraViewMode.Orthographic)
            {
                cameraDistance += bounds.size.magnitude;
            }

            cam.transform.rotation = ViewRotation;
            cam.transform.position = ViewCenter - cam.transform.forward * cameraDistance;

            cam.cullingMask = ViewLayer;
            cam.fieldOfView = FieldOfView;
            cam.orthographic = Projection == CameraViewMode.Orthographic;
            cam.orthographicSize = Distance;
            cam.farClipPlane = Mathf.Max(RenderDistance, Vector3.Distance(cam.transform.position, bounds.center) + bounds.extents.magnitude);
            cam.renderingPath = RenderType == RenderModes.VertexLit ? RenderingPath.VertexLit : RenderingPath.UsePlayerSettings;
        }

        private int GetRenderersLayers()
        {
            int layers = 0;

            foreach (Renderer meshRenderer in MesheRenderers)
            {
                layers |= 1 << meshRenderer.gameObject.layer;
            }

            return layers;
        }

        private Bounds GetRenderersBounds()
        {
            if (MesheRenderers.Length == 0) return new Bounds(transform.position, Vector3.zero);

            Bounds bounds = MesheRenderers[0].bounds;

            foreach (Renderer meshRenderer in MesheRenderers)
            {
                bounds.Encapsulate(meshRenderer.bounds);
            }

            return bounds;
        }

        public void ClearAllTemporaryReferences()
        {
            DestroyImmediate(currentrendertexture);
            DestroyImmediate(CaptureTexture);
            DestroyImmediate(IconMaterial);
            DestroyImmediate(SolidColorMaterial);

            if (cam != null)
            {
                DestroyImmediate(cam.gameObject);
            }
        }
        #endregion

        #region ISOLATION
        private void HideOtherObjects()
        {
#if UNITY_2022_2_OR_NEWER
            Renderer[] sceneRenderers = FindObjectsByType<Renderer>(FindObjectsSortMode.None);
#else
            Renderer[] sceneRenderers = FindObjectsOfType<Renderer>();
#endif

            foreach (Renderer sceneRenderer in sceneRenderers)
            {
                if (sceneRenderer.forceRenderingOff || sceneRenderer.transform.IsChildOf(transform)) continue;

                sceneRenderer.forceRenderingOff = true;
                HiddenRenderers.Add(sceneRenderer);
            }

            foreach (Terrain terrain in Terrain.activeTerrains)
            {
                if (terrain.enabled == false) continue;

                terrain.enabled = false;
                HiddenTerrains.Add(terrain);
            }
        }

        private void ShowOtherObjects()
        {
            foreach (Renderer hiddenRenderer in HiddenRenderers)
            {
                hiddenRenderer.forceRenderingOff = false;
            }

            foreach (Terrain hiddenTerrain in HiddenTerrains)
            {
                hiddenTerrain.enabled = true;
            }

            HiddenRenderers.Clear();
            HiddenTerrains.Clear();
        }
        #endregion

        #region FRAMING
        public void FrameObject()
        {
            MesheRenderers = GetComponentsInChildren<Renderer>();
            if (MesheRenderers.Length == 0) return;

            Bounds bounds = GetRenderersBounds();
            float narrowestSide = Mathf.Min(1, (float)IconSize.x / IconSize.y);
            bool previousIsolateObject = IsolateObject;

            CenterOffset = bounds.center - transform.position;
            Distance = bounds.extents.magnitude / narrowestSide;

            if (Projection == CameraViewMode.Perspective)
            {
                Distance /= Mathf.Sin(HalfViewAngle);
            }

            IsolateObject = true;

            // In perspective, the visible size changes with the distance and needs some attempts to fit.
            for (int i = 0; i < 8; i++)
            {
                RenderIcon();
                FitVisibleArea(GetVisibleArea());
            }

            IsolateObject = previousIsolateObject;
        }

        private void FitVisibleArea(Rect visibleArea)
        {
            if (visibleArea.width == 0) return;

            CenterOffset += ViewRotation * Vector2.Scale(visibleArea.center - Vector2.one * 0.5f, ViewSize);
            Distance *= Mathf.Max(visibleArea.width, visibleArea.height) / (1 - FramePadding * 2);
        }

        // From 0 to 1, in the icon size.
        private Rect GetVisibleArea()
        {
            Texture2D iconTexture = ConvertRenderTextureTo2DTexture(currentrendertexture);
            Color32[] pixels = iconTexture.GetPixels32();
            Vector2Int iconSize = new Vector2Int(iconTexture.width, iconTexture.height);
            DestroyImmediate(iconTexture);

            Vector2Int minPixel = iconSize;
            Vector2Int maxPixel = Vector2Int.zero;

            for (int i = 0; i < pixels.Length; i++)
            {
                if (pixels[i].a == 0) continue;

                Vector2Int pixel = new Vector2Int(i % iconSize.x, i / iconSize.x);
                minPixel = Vector2Int.Min(minPixel, pixel);
                maxPixel = Vector2Int.Max(maxPixel, pixel + Vector2Int.one);
            }

            if (maxPixel == Vector2Int.zero) return Rect.zero;

            return Rect.MinMaxRect((float)minPixel.x / iconSize.x, (float)minPixel.y / iconSize.y, (float)maxPixel.x / iconSize.x, (float)maxPixel.y / iconSize.y);
        }
        #endregion

        #region MATERIALS
        private void SetRenderersMaterialsToSolidColor()
        {
            if (SolidColorMaterial == null)
            {
                SolidColorMaterial = new Material(Resources.Load<Material>("SolidColor")) { hideFlags = HideFlags.HideAndDontSave };
            }

            SolidColorMaterial.color = VectorColor;

            foreach (Renderer meshRenderer in MesheRenderers)
            {
                Material[] originalMaterials = meshRenderer.sharedMaterials;
                Material[] solidColorMaterials = new Material[originalMaterials.Length];

                for (int Material_ID = 0; Material_ID < solidColorMaterials.Length; Material_ID++)
                {
                    solidColorMaterials[Material_ID] = SolidColorMaterial;
                }

                PreviousMeshMaterials.Add(originalMaterials);
                meshRenderer.sharedMaterials = solidColorMaterials;
            }
        }

        private void SetRenderersMaterialsToOriginalColors()
        {
            for (int Mesh_ID = 0; Mesh_ID < PreviousMeshMaterials.Count; Mesh_ID++)
            {
                MesheRenderers[Mesh_ID].sharedMaterials = PreviousMeshMaterials[Mesh_ID];
            }

            PreviousMeshMaterials.Clear();
        }
        #endregion

        #region SAVE
        public void SaveTexture()
        {
            if (currentrendertexture == null)
            {
                Debug.LogError("Could not save because render texture is null");
                return;
            }

            string folder = "Assets/" + PathToSave.Trim('/');

            if (AssetDatabase.IsValidFolder(folder) == false)
            {
                folder = "Assets";
            }

            string iconName = string.Join("_", gameObject.name.Split(System.IO.Path.GetInvalidFileNameChars()));
            string path = EditorUtility.SaveFilePanelInProject("Save Icon", iconName + " Icon", "png", "Choose where to save the icon", folder);
            if (string.IsNullOrEmpty(path)) return;

            Texture2D iconTexture = ConvertRenderTextureTo2DTexture(currentrendertexture);
            System.IO.File.WriteAllBytes(path, iconTexture.EncodeToPNG());
            DestroyImmediate(iconTexture);

            ImportAsSprite(path);
            Debug.Log("Your icon has been saved on folder:   " + path, AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        }

        private void ImportAsSprite(string path)
        {
            AssetDatabase.ImportAsset(path);

            TextureImporter textureImporter = (TextureImporter)AssetImporter.GetAtPath(path);
            textureImporter.textureType = TextureImporterType.Sprite;
            textureImporter.spriteImportMode = SpriteImportMode.Single;
            textureImporter.alphaIsTransparency = true;
            textureImporter.SaveAndReimport();
        }

        public Texture2D ConvertRenderTextureTo2DTexture(RenderTexture rTex)
        {
            RenderTexture previousRenderTexture = RenderTexture.active;
            RenderTexture.active = rTex;

            Texture2D tex = new Texture2D(rTex.width, rTex.height, TextureFormat.ARGB32, false);
            tex.ReadPixels(new Rect(0, 0, rTex.width, rTex.height), 0, 0);
            tex.Apply();

            RenderTexture.active = previousRenderTexture;
            return tex;
        }
        #endregion
    }
}

#endif
