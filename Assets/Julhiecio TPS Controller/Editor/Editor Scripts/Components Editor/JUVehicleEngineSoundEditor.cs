#if UNITY_EDITOR

using System;
using System.Reflection;
using JUTPS.VehicleSystem;
using JUTPSEditor;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace JUTPS.CustomEditors
{
    [CustomEditor(typeof(JUVehicleEngineSound))]
    public class JUVehicleEngineSoundEditor : Editor
    {
        private const float TabIconSize = 16;
        private const float PreviewIconSize = 12;
        private const float PreviewButtonWidth = 24;
        private const float FieldSpacing = 2;
        private const float SectionSpace = 6;
        private const float RulerHeight = 40;
        private const float RulerMarkWidth = 2;
        private const float RulerTooltipWidth = 10;
        private const float RulerIndexWidth = 18;
        private const float LegendIconSize = 8;

        private static readonly Color RulerColor = new Color(0.16f, 0.16f, 0.16f);
        private static readonly Color OnThrottleColor = new Color(0.95f, 0.75f, 0.3f);
        private static readonly Color OffThrottleColor = new Color(0.35f, 0.62f, 0.95f);
        private static readonly Color GearShiftColor = new Color(0.95f, 0.95f, 0.95f);
        private static readonly Color DownshiftColor = new Color(0.5f, 0.5f, 0.5f);
        private static readonly Color NeedleColor = new Color(0.92f, 0.36f, 0.32f);

        private static readonly Type AudioUtilType = typeof(Editor).Assembly.GetType("UnityEditor.AudioUtil");
        private static readonly MethodInfo PlayClipMethod = GetAudioUtilMethod("PlayPreviewClip", typeof(AudioClip), typeof(int), typeof(bool));
        private static readonly MethodInfo StopClipsMethod = GetAudioUtilMethod("StopAllPreviewClips");
        private static readonly MethodInfo IsClipPlayingMethod = GetAudioUtilMethod("IsPreviewClipPlaying");

        private bool isMotorOpen;
        private bool isEngineRPMOpen;
        private bool isLayersOpen;
        private bool isShiftAndBackfireOpen;
        private bool isNitroOpen;
        private bool isStatesOpen;

        private ReorderableList layersList;
        private AudioClip previewClip;

        private JUVehicleEngineSound EngineSound => (JUVehicleEngineSound)target;
        private bool CanPreviewClips => PlayClipMethod != null && StopClipsMethod != null && IsClipPlayingMethod != null;

        private void OnEnable()
        {
            isMotorOpen = LoadTabState(nameof(isMotorOpen), true);
            isEngineRPMOpen = LoadTabState(nameof(isEngineRPMOpen));
            isLayersOpen = LoadTabState(nameof(isLayersOpen));
            isShiftAndBackfireOpen = LoadTabState(nameof(isShiftAndBackfireOpen));
            isNitroOpen = LoadTabState(nameof(isNitroOpen));
            isStatesOpen = LoadTabState(nameof(isStatesOpen));

            CreateLayersList();
        }

        private void OnDisable()
        {
            SaveTabState(nameof(isMotorOpen), isMotorOpen);
            SaveTabState(nameof(isEngineRPMOpen), isEngineRPMOpen);
            SaveTabState(nameof(isLayersOpen), isLayersOpen);
            SaveTabState(nameof(isShiftAndBackfireOpen), isShiftAndBackfireOpen);
            SaveTabState(nameof(isNitroOpen), isNitroOpen);
            SaveTabState(nameof(isStatesOpen), isStatesOpen);

            StopPreview();
        }

        public override bool RequiresConstantRepaint()
        {
            return previewClip != null || (Application.isPlaying && (isStatesOpen || isLayersOpen));
        }

        public override void OnInspectorGUI()
        {
            using JUInspectorScope inspectorScope = new JUInspectorScope();

            serializedObject.Update();
            PreviewEndCheck();

            GUIStyle tabStyle = CustomEditorStyles.Toolbar();
            CustomEditorUtilities.JUTPSTitle("Engine Sound");
            DrawWarnings();
            EditorGUIUtility.SetIconSize(new Vector2(TabIconSize, TabIconSize));

            isMotorOpen = GUILayout.Toggle(isMotorOpen, JUWizardIcons.Content("AudioSource Icon", "Motor"), tabStyle);
            DrawMotor();

            isEngineRPMOpen = GUILayout.Toggle(isEngineRPMOpen, JUWizardIcons.Content("SettingsIcon", "Engine RPM"), tabStyle);
            DrawEngineRPM();

            isLayersOpen = GUILayout.Toggle(isLayersOpen, JUWizardIcons.Content("AudioClip Icon", "Layers"), tabStyle);
            DrawLayers();

            isShiftAndBackfireOpen = GUILayout.Toggle(isShiftAndBackfireOpen, JUWizardIcons.Content("WheelCollider Icon", "Shift And Backfire"), tabStyle);
            DrawShiftAndBackfire();

            isNitroOpen = GUILayout.Toggle(isNitroOpen, JUWizardIcons.Content("ParticleSystem Icon", "Nitro"), tabStyle);
            DrawNitro();

            if (Application.isPlaying)
            {
                isStatesOpen = GUILayout.Toggle(isStatesOpen, JUWizardIcons.Content("PlayButton", "States"), tabStyle);
                DrawStates();
            }

            EditorGUIUtility.SetIconSize(Vector2.zero);
            serializedObject.ApplyModifiedProperties();
        }

        #region SETTINGS
        private void DrawWarnings()
        {
            if (EngineSound.GetComponent<JUVehicle>() == null)
            {
                GUILayout.Label("There is no JU Vehicle on this object, the engine sound needs one to work.", CustomEditorStyles.WarningStyle());
            }

            if (serializedObject.FindProperty(nameof(JUVehicleEngineSound.MotorLoopAudioSource)).objectReferenceValue == null)
            {
                GUILayout.Label("Motor Loop Audio Source is missing, the engine will be silent.", CustomEditorStyles.WarningStyle());
            }
        }

        private void DrawMotor()
        {
            if (!isMotorOpen) return;

            DrawProperty(nameof(JUVehicleEngineSound.StartMotorAudioSource));
            DrawClip(nameof(JUVehicleEngineSound.StartMotorAudioClip));
            DrawProperty(nameof(JUVehicleEngineSound.StartDelay));

            DrawProperty(nameof(JUVehicleEngineSound.MotorLoopAudioSource));
            DrawClip(nameof(JUVehicleEngineSound.MotorLoopAudioClip));
            DrawProperty(nameof(JUVehicleEngineSound.RevAudioSource));
            DrawClip(nameof(JUVehicleEngineSound.RevAudioClip));

            GUILayout.Space(SectionSpace);
            DrawProperty(nameof(JUVehicleEngineSound.IdleVolume));
            DrawProperty(nameof(JUVehicleEngineSound.AccelerateVolume));
            DrawProperty(nameof(JUVehicleEngineSound.IdlePitch));
            DrawProperty(nameof(JUVehicleEngineSound.MinPitch));
            DrawProperty(nameof(JUVehicleEngineSound.MaxPitch));

            GUILayout.Space(SectionSpace);
            DrawProperty(nameof(JUVehicleEngineSound.AccelerateSpeed));
            DrawProperty(nameof(JUVehicleEngineSound.DecelerateSpeed));
            DrawProperty(nameof(JUVehicleEngineSound.InputInfluence));
            DrawProperty(nameof(JUVehicleEngineSound.VehicleSpeedInfluence));

            GUILayout.Space(SectionSpace);
            SerializedProperty muteOnIdle = DrawProperty(nameof(JUVehicleEngineSound.MuteOnIdle));

            EditorGUI.BeginDisabledGroup(!muteOnIdle.boolValue);
            DrawProperty(nameof(JUVehicleEngineSound.MuteIdleSpeed));
            EditorGUI.EndDisabledGroup();

            DrawProperty(nameof(JUVehicleEngineSound.StoppingPitch));
            DrawProperty(nameof(JUVehicleEngineSound.StoppingSpeed));
            DrawProperty(nameof(JUVehicleEngineSound.UseDistanceCulling));
            GUILayout.Space(SectionSpace);
        }

        private void DrawEngineRPM()
        {
            if (!isEngineRPMOpen) return;

            DrawProperty(nameof(JUVehicleEngineSound.IdleRPM));
            DrawProperty(nameof(JUVehicleEngineSound.MaxRPM));
            DrawProperty(nameof(JUVehicleEngineSound.GearCount));
            DrawProperty(nameof(JUVehicleEngineSound.UseReverseGear));
            DrawProperty(nameof(JUVehicleEngineSound.TopSpeed));
            DrawProperty(nameof(JUVehicleEngineSound.GearShiftRPM));
            DrawProperty(nameof(JUVehicleEngineSound.DownshiftRPM));
            DrawProperty(nameof(JUVehicleEngineSound.GearShiftTime));
            GUILayout.Space(SectionSpace);
        }

        private void DrawShiftAndBackfire()
        {
            if (!isShiftAndBackfireOpen) return;

            DrawClip(nameof(JUVehicleEngineSound.GearShiftAudioClip));

            GUILayout.Space(SectionSpace);
            SerializedProperty downshiftClips = serializedObject.FindProperty(nameof(JUVehicleEngineSound.DownshiftAudioClips));
            EditorGUILayout.PropertyField(downshiftClips, new GUIContent(downshiftClips.displayName, "Element 0 is the shift to the first gear."));
            DrawProperty(nameof(JUVehicleEngineSound.DownshiftRecordedRPM));

            GUILayout.Space(SectionSpace);
            DrawProperty(nameof(JUVehicleEngineSound.BackfireAudioClips));
            DrawProperty(nameof(JUVehicleEngineSound.BackfireMinRPM));
            GUILayout.Space(SectionSpace);
        }

        private void DrawNitro()
        {
            if (!isNitroOpen) return;

            DrawProperty(nameof(JUVehicleEngineSound.NitroPitchBoost));
            DrawProperty(nameof(JUVehicleEngineSound.NitroVolumeBoost));
            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region LAYERS
        private void CreateLayersList()
        {
            SerializedProperty layers = serializedObject.FindProperty(nameof(JUVehicleEngineSound.Layers));

            layersList = new ReorderableList(serializedObject, layers, true, true, true, true);
            layersList.elementHeight = (EditorGUIUtility.singleLineHeight + FieldSpacing) * 3 + SectionSpace;
            layersList.drawHeaderCallback = DrawLayersHeader;
            layersList.drawElementCallback = DrawLayer;
        }

        private void DrawLayers()
        {
            if (!isLayersOpen) return;

            GUILayout.Space(SectionSpace);
            DrawRPMRuler();
            GUILayout.Space(SectionSpace);

            if (layersList.serializedProperty.arraySize == 0)
            {
                EditorGUILayout.LabelField("Without layers only the Motor Loop Audio Clip is used", EditorStyles.centeredGreyMiniLabel);
            }

            layersList.DoLayoutList();
            DrawClip(nameof(JUVehicleEngineSound.LimiterAudioClip));
            GUILayout.Space(SectionSpace);
        }

        private void DrawLayersHeader(Rect rect)
        {
            SerializedProperty layers = layersList.serializedProperty;

            EditorGUI.LabelField(rect, EditorGUI.BeginProperty(rect, new GUIContent(layers.displayName), layers));
            EditorGUI.EndProperty();
        }

        private void DrawLayer(Rect rect, int index, bool isActive, bool isFocused)
        {
            SerializedProperty layer = layersList.serializedProperty.GetArrayElementAtIndex(index);
            float lineHeight = EditorGUIUtility.singleLineHeight;
            Rect fieldRect = new Rect(rect.x, rect.y + FieldSpacing, rect.width, lineHeight);

            DrawClip(fieldRect, layer.FindPropertyRelative(nameof(JUVehicleEngineSound.EngineSoundLayer.Clip)));

            fieldRect.y += lineHeight + FieldSpacing;
            EditorGUI.PropertyField(fieldRect, layer.FindPropertyRelative(nameof(JUVehicleEngineSound.EngineSoundLayer.RecordedRPM)));

            fieldRect.y += lineHeight + FieldSpacing;
            EditorGUI.PropertyField(fieldRect, layer.FindPropertyRelative(nameof(JUVehicleEngineSound.EngineSoundLayer.IsOffThrottle)));
        }
        #endregion

        #region RPM RULER
        private void DrawRPMRuler()
        {
            Rect rulerRect = EditorGUILayout.GetControlRect(false, RulerHeight);
            EditorGUI.DrawRect(rulerRect, RulerColor);

            float gearShiftRPM = GetFloat(nameof(JUVehicleEngineSound.GearShiftRPM));
            float downshiftRPM = GetFloat(nameof(JUVehicleEngineSound.DownshiftRPM));

            DrawRulerMark(rulerRect, rulerRect, gearShiftRPM, GearShiftColor, $"Gear Shift\n{gearShiftRPM:0} RPM");
            DrawRulerMark(rulerRect, rulerRect, downshiftRPM, DownshiftColor, $"Downshift\n{downshiftRPM:0} RPM");

            for (int i = 0; i < layersList.serializedProperty.arraySize; i++)
            {
                DrawLayerMark(rulerRect, i);
            }

            if (Application.isPlaying)
            {
                DrawRulerMark(rulerRect, rulerRect, EngineSound.CurrentRPM, NeedleColor, $"Current RPM\n{EngineSound.CurrentRPM:0} RPM");
            }

            DrawRulerLimits();
            DrawRulerLegend();
        }

        private void DrawLayerMark(Rect rulerRect, int index)
        {
            SerializedProperty layer = layersList.serializedProperty.GetArrayElementAtIndex(index);
            UnityEngine.Object clip = layer.FindPropertyRelative(nameof(JUVehicleEngineSound.EngineSoundLayer.Clip)).objectReferenceValue;
            float recordedRPM = layer.FindPropertyRelative(nameof(JUVehicleEngineSound.EngineSoundLayer.RecordedRPM)).floatValue;
            bool isOffThrottle = layer.FindPropertyRelative(nameof(JUVehicleEngineSound.EngineSoundLayer.IsOffThrottle)).boolValue;

            Rect markArea = new Rect(rulerRect.x, rulerRect.y, rulerRect.width, rulerRect.height * 0.5f);
            if (isOffThrottle) markArea.y = markArea.yMax;

            string clipName = clip != null ? clip.name : "No clip";
            string throttleName = isOffThrottle ? "Off Throttle" : "On Throttle";
            Rect markRect = DrawRulerMark(rulerRect, markArea, recordedRPM, isOffThrottle ? OffThrottleColor : OnThrottleColor, $"{clipName}\n{recordedRPM:0} RPM, {throttleName}");

            bool fitsOnRight = markRect.xMax + RulerIndexWidth <= rulerRect.xMax;
            float indexX = fitsOnRight ? markRect.xMax : markRect.x - RulerIndexWidth;
            GUI.Label(new Rect(indexX, markArea.y, RulerIndexWidth, markArea.height), index.ToString(), EditorStyles.whiteMiniLabel);
        }

        private Rect DrawRulerMark(Rect rulerRect, Rect markArea, float rpm, Color color, string tooltip)
        {
            float position = Mathf.InverseLerp(GetFloat(nameof(JUVehicleEngineSound.IdleRPM)), GetFloat(nameof(JUVehicleEngineSound.MaxRPM)), rpm);
            float markX = Mathf.Lerp(rulerRect.x, rulerRect.xMax - RulerMarkWidth, position);
            Rect markRect = new Rect(markX, markArea.y, RulerMarkWidth, markArea.height);

            EditorGUI.DrawRect(markRect, color);
            GUI.Label(new Rect(markRect.center.x - RulerTooltipWidth * 0.5f, markArea.y, RulerTooltipWidth, markArea.height), new GUIContent(string.Empty, tooltip));

            return markRect;
        }

        private void DrawRulerLimits()
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label($"Idle {GetFloat(nameof(JUVehicleEngineSound.IdleRPM)):0}", EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
            GUILayout.Label($"Max {GetFloat(nameof(JUVehicleEngineSound.MaxRPM)):0}", EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();
        }

        private void DrawRulerLegend()
        {
            Rect legendRect = EditorGUILayout.GetControlRect();
            legendRect.width /= 4;

            DrawLegendItem(legendRect, 0, "On Throttle", OnThrottleColor);
            DrawLegendItem(legendRect, 1, "Off Throttle", OffThrottleColor);
            DrawLegendItem(legendRect, 2, "Gear Shift", GearShiftColor);
            DrawLegendItem(legendRect, 3, "Downshift", DownshiftColor);
        }

        private void DrawLegendItem(Rect rect, int column, string text, Color color)
        {
            rect.x += rect.width * column;
            EditorGUI.DrawRect(new Rect(rect.x, rect.center.y - LegendIconSize * 0.5f, LegendIconSize, LegendIconSize), color);

            rect.xMin += LegendIconSize + FieldSpacing;
            GUI.Label(rect, text, EditorStyles.miniLabel);
        }
        #endregion

        #region CLIP PREVIEW
        private void DrawClip(string propertyName)
        {
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            DrawClip(EditorGUILayout.GetControlRect(true, EditorGUI.GetPropertyHeight(property)), property);
        }

        private void DrawClip(Rect rect, SerializedProperty property)
        {
            if (CanPreviewClips)
            {
                float buttonHeight = EditorGUIUtility.singleLineHeight;
                Rect buttonRect = new Rect(rect.xMax - PreviewButtonWidth, rect.yMax - buttonHeight, PreviewButtonWidth, buttonHeight);

                DrawPreviewButton(buttonRect, property.objectReferenceValue as AudioClip);
                rect.width -= PreviewButtonWidth + FieldSpacing;
            }

            EditorGUI.PropertyField(rect, property);
        }

        private void DrawPreviewButton(Rect rect, AudioClip clip)
        {
            bool isPlayingClip = clip != null && clip == previewClip;
            GUIContent content = new GUIContent(JUWizardIcons.Load("PlayButton"), isPlayingClip ? "Stop" : "Play");

            EditorGUI.BeginDisabledGroup(clip == null);
            EditorGUIUtility.SetIconSize(new Vector2(PreviewIconSize, PreviewIconSize));

            if (GUI.Toggle(rect, isPlayingClip, content, EditorStyles.miniButton) != isPlayingClip)
            {
                StopPreview();
                if (!isPlayingClip) PlayPreview(clip);
            }

            EditorGUIUtility.SetIconSize(new Vector2(TabIconSize, TabIconSize));
            EditorGUI.EndDisabledGroup();
        }

        private void PlayPreview(AudioClip clip)
        {
            PlayClipMethod.Invoke(null, new object[] { clip, 0, false });
            previewClip = clip;
        }

        private void StopPreview()
        {
            if (previewClip == null) return;

            StopClipsMethod.Invoke(null, null);
            previewClip = null;
        }

        private void PreviewEndCheck()
        {
            if (previewClip == null || (bool)IsClipPlayingMethod.Invoke(null, null)) return;

            previewClip = null;
        }

        private static MethodInfo GetAudioUtilMethod(string methodName, params Type[] parameterTypes)
        {
            return AudioUtilType?.GetMethod(methodName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, parameterTypes, null);
        }
        #endregion

        #region STATES
        private void DrawStates()
        {
            if (!isStatesOpen) return;

            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.FloatField("Current RPM", EngineSound.CurrentRPM);

            Rect barRect = EditorGUI.PrefixLabel(EditorGUILayout.GetControlRect(), new GUIContent("Normalized RPM"));
            EditorGUI.ProgressBar(barRect, EngineSound.NormalizedRPM, $"{EngineSound.NormalizedRPM * 100:0}%");

            EditorGUILayout.IntField("Current Gear", EngineSound.CurrentGear);
            EditorGUILayout.FloatField("Engine Load", EngineSound.EngineLoad);
            EditorGUILayout.Toggle("Is Culled", EngineSound.IsCulled);
            EditorGUILayout.Toggle("Is On Limiter", EngineSound.GetComponent<JUVehicle>() != null && EngineSound.IsOnLimiter);
            EditorGUILayout.Toggle("Is Using Nitro", EngineSound.IsUsingNitro);
            EditorGUI.EndDisabledGroup();

            GUILayout.Space(SectionSpace);
        }
        #endregion

        #region UTILITIES
        private SerializedProperty DrawProperty(string propertyName)
        {
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            EditorGUILayout.PropertyField(property);

            return property;
        }

        private float GetFloat(string propertyName)
        {
            return serializedObject.FindProperty(propertyName).floatValue;
        }

        private static bool LoadTabState(string tabName, bool defaultValue = false)
        {
            return EditorPrefs.GetBool($"{nameof(JUVehicleEngineSoundEditor)}.{tabName}", defaultValue);
        }

        private static void SaveTabState(string tabName, bool isOpen)
        {
            EditorPrefs.SetBool($"{nameof(JUVehicleEngineSoundEditor)}.{tabName}", isOpen);
        }
        #endregion
    }
}

#endif
