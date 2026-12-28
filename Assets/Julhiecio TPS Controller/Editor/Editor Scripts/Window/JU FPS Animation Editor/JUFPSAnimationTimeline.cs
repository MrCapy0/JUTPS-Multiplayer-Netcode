#if UNITY_EDITOR

using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using JUTPS.FPSAnimation;
using UnityEditor;
using UnityEngine;

namespace JUTPSEditor
{
    public enum JUFPSTimelineAction { None, ChangeTime, MoveKeyframes, AddKeyframe }

    public class JUFPSAnimationTimeline
    {
        private const string KeyframeIcon = "Animation.EventMarker";
        private const float Height = 66;
        private const float RulerHeight = 24;
        private const float EventsHeight = 16;
        private const float SidePadding = 12;
        private const float KeyframeWidth = 16;
        private const float LabelWidth = 80;
        // A double click closer than this to a keyframe does not add another one.
        private const float MinKeyframeDistance = 14;
        // Editing closer than this to a keyframe changes it instead of adding another one.
        private const float CloseKeyframeTime = 0.02f;
        private const int RulerDivisions = 10;

        private readonly Color RulerColor = new Color(0.4f, 0.4f, 0.4f);
        private readonly Color PlayheadColor = new Color(0.95f, 0.95f, 0.95f);
        private readonly Color KeyframeColor = new Color(0.8f, 0.8f, 0.8f);
        private readonly Color SelectedKeyframeColor = new Color(0.35f, 0.62f, 0.95f);
        private readonly Color LoopEndColor = new Color(0.8f, 0.8f, 0.8f, 0.35f);
        private readonly Color DamageColor = new Color(0.92f, 0.36f, 0.32f, 0.25f);
        private readonly Color NextAttackColor = new Color(0.95f, 0.75f, 0.3f);

        private GUIStyle LabelStyle;
        private GUIStyle CenteredLabelStyle;

        private readonly HashSet<int> SelectedIndices = new HashSet<int>();
        private bool IsDraggingKeyframe;
        private bool HasMovedKeyframe;

        public float Time { get; set; }
        // The last selected keyframe, it is the one that shows its values.
        public int SelectedIndex { get; private set; } = -1;
        public int SelectionCount => SelectedIndices.Count;

        #region SELECTION
        public bool IsSelected(int index)
        {
            return SelectedIndices.Contains(index);
        }

        public List<JUFPSKeyframe> GetSelectedKeyframes(JUFPSAnimation animation)
        {
            return animation.Keyframes.Where((keyframe, index) => IsSelected(index)).ToList();
        }

        public JUFPSKeyframe GetSelectedKeyframe(JUFPSAnimation animation)
        {
            return SelectedIndex >= 0 && SelectedIndex < animation.Keyframes.Count ? animation.Keyframes[SelectedIndex] : null;
        }

        public void Select(JUFPSAnimation animation, int index)
        {
            SelectedIndices.Clear();
            AddToSelection(animation, Mathf.Clamp(index, -1, animation.Keyframes.Count - 1));
        }

        public void SelectKeyframes(JUFPSAnimation animation, List<JUFPSKeyframe> keyframes, JUFPSKeyframe lastKeyframe)
        {
            SelectedIndices.Clear();

            foreach (JUFPSKeyframe keyframe in keyframes)
            {
                SelectedIndices.Add(animation.Keyframes.IndexOf(keyframe));
            }

            AddToSelection(animation, animation.Keyframes.IndexOf(lastKeyframe));
        }

        public void ToggleSelection(JUFPSAnimation animation, int index)
        {
            if (!IsSelected(index))
            {
                AddToSelection(animation, index);
                return;
            }

            SelectedIndices.Remove(index);
            if (index == SelectedIndex) AddToSelection(animation, SelectionCount > 0 ? SelectedIndices.Max() : -1);
        }

        // Undo can remove keyframes that were selected.
        public void RemoveMissingKeyframes(JUFPSAnimation animation)
        {
            SelectedIndices.RemoveWhere(index => index >= animation.Keyframes.Count);

            int index = IsSelected(SelectedIndex) || SelectionCount == 0 ? SelectedIndex : SelectedIndices.Max();
            AddToSelection(animation, index < animation.Keyframes.Count ? index : -1);
        }

        private void AddToSelection(JUFPSAnimation animation, int index)
        {
            SelectedIndex = index;
            if (index < 0) return;

            SelectedIndices.Add(index);
            Time = animation.Keyframes[index].Time;
        }

        public int GetPreviousIndex(JUFPSAnimation animation)
        {
            return SelectedIndex >= 0 ? SelectedIndex - 1 : animation.Keyframes.FindLastIndex(keyframe => keyframe.Time <= Time);
        }

        // Returns -1 when there is no keyframe after the current time.
        public int GetNextIndex(JUFPSAnimation animation)
        {
            if (SelectedIndex < 0) return animation.Keyframes.FindIndex(keyframe => keyframe.Time > Time);

            return SelectedIndex < animation.Keyframes.Count - 1 ? SelectedIndex + 1 : -1;
        }

        // Returns -1 when there is no keyframe close to the current time.
        public int GetCloseIndex(JUFPSAnimation animation)
        {
            int closeIndex = -1;
            float closestDistance = CloseKeyframeTime;

            for (int i = 0; i < animation.Keyframes.Count; i++)
            {
                float distance = Mathf.Abs(animation.Keyframes[i].Time - Time);
                if (animation.Loop) distance = Mathf.Min(distance, 1 - distance);
                if (distance >= closestDistance) continue;

                closestDistance = distance;
                closeIndex = i;
            }

            return closeIndex;
        }

        // Moving the playhead out of the keyframe removes the selection.
        public void SetTime(float time)
        {
            Time = time;
            SelectedIndex = -1;
            SelectedIndices.Clear();
        }
        #endregion

        public JUFPSTimelineAction Draw(JUFPSAnimation animation, bool showAttackEvents)
        {
            Rect rect = GUILayoutUtility.GetRect(0, Height, GUILayout.ExpandWidth(true));
            Rect lineRect = new Rect(rect.x + SidePadding, rect.y, rect.width - SidePadding * 2, rect.height);

            if (Event.current.type == EventType.Repaint)
            {
                InitializeStyles();
                JUWindowElements.DrawArea(rect);
                if (showAttackEvents) DrawAttackEvents(lineRect, animation);
                DrawRuler(lineRect);
                DrawKeyframes(lineRect, animation);
                EditorGUI.DrawRect(new Rect(GetPosition(lineRect, Time), rect.y, 1, rect.height), PlayheadColor);
            }

            return HandleMouse(rect, lineRect, animation);
        }

        #region DRAWING
        private void DrawRuler(Rect lineRect)
        {
            for (int i = 0; i <= RulerDivisions; i++)
            {
                float time = i / (float)RulerDivisions;
                float position = GetPosition(lineRect, time);
                bool hasLabel = i % 2 == 0;

                EditorGUI.DrawRect(new Rect(position, lineRect.y + 1, 1, hasLabel ? 6 : 4), RulerColor);
                if (hasLabel) GUI.Label(new Rect(position - LabelWidth * 0.5f, lineRect.y + 7, LabelWidth, 14), time.ToString("0.0", CultureInfo.InvariantCulture), CenteredLabelStyle);
            }
        }

        private void DrawAttackEvents(Rect lineRect, JUFPSAnimation animation)
        {
            float labelY = lineRect.yMax - EventsHeight;

            float start = GetPosition(lineRect, animation.DamageStart);
            float end = GetPosition(lineRect, animation.DamageEnd);
            EditorGUI.DrawRect(new Rect(start, lineRect.y + 1, Mathf.Max(0, end - start), lineRect.height - 2), DamageColor);
            GUI.Label(new Rect(start + 3, labelY, Mathf.Max(0, end - start - 3), EventsHeight), "Damage", LabelStyle);

            float nextAttack = GetPosition(lineRect, animation.NextAttackTime);
            EditorGUI.DrawRect(new Rect(nextAttack, lineRect.y + 1, 1, lineRect.height - 2), NextAttackColor);
            GUI.Label(new Rect(nextAttack + 3, labelY, Mathf.Max(0, lineRect.xMax - nextAttack - 3), EventsHeight), "Next Attack", LabelStyle);
        }

        private void DrawKeyframes(Rect lineRect, JUFPSAnimation animation)
        {
            Texture icon = JUWizardIcons.Load(KeyframeIcon);
            if (HasLoopEnd(animation)) DrawKeyframe(GetKeyframeRect(lineRect, 1), icon, LoopEndColor);

            for (int i = 0; i < animation.Keyframes.Count; i++)
            {
                DrawKeyframe(GetKeyframeRect(lineRect, animation.Keyframes[i].Time), icon, IsSelected(i) ? SelectedKeyframeColor : KeyframeColor);
            }
        }

        private void DrawKeyframe(Rect keyframeRect, Texture icon, Color color)
        {
            if (icon)
            {
                GUI.DrawTexture(keyframeRect, icon, ScaleMode.ScaleToFit, true, 0, color, 0, 0);
            }
            else
            {
                EditorGUI.DrawRect(keyframeRect, color);
            }
        }

        // The hands go back to the first keyframe at the end of a loop.
        private bool HasLoopEnd(JUFPSAnimation animation)
        {
            return animation.Loop && animation.Keyframes.Count > 1 && animation.Keyframes[0].Time < JUFPSAnimation.MinKeyframeInterval;
        }

        private Rect GetKeyframeRect(Rect lineRect, float time)
        {
            return new Rect(GetPosition(lineRect, time) - KeyframeWidth * 0.5f, lineRect.y + RulerHeight, KeyframeWidth, lineRect.height - RulerHeight - EventsHeight - 2);
        }

        private float GetPosition(Rect lineRect, float time)
        {
            return Mathf.Lerp(lineRect.x, lineRect.xMax, time);
        }

        private void InitializeStyles()
        {
            if (LabelStyle != null) return;

            LabelStyle = new GUIStyle(EditorStyles.miniLabel) { clipping = TextClipping.Clip };
            CenteredLabelStyle = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter };
        }
        #endregion

        #region MOUSE
        private JUFPSTimelineAction HandleMouse(Rect rect, Rect lineRect, JUFPSAnimation animation)
        {
            Event currentEvent = Event.current;
            int controlID = GUIUtility.GetControlID(FocusType.Passive);
            float mouseTime = Mathf.InverseLerp(lineRect.x, lineRect.xMax, currentEvent.mousePosition.x);
            JUFPSTimelineAction action = JUFPSTimelineAction.ChangeTime;

            switch (currentEvent.GetTypeForControl(controlID))
            {
                case EventType.MouseDown:
                    if (currentEvent.button != 0 || !rect.Contains(currentEvent.mousePosition)) return JUFPSTimelineAction.None;

                    GUIUtility.keyboardControl = 0;

                    if (currentEvent.clickCount == 2 && !currentEvent.shift && IsFarFromKeyframes(lineRect, animation, currentEvent.mousePosition.x))
                    {
                        SetTime(mouseTime);
                        action = JUFPSTimelineAction.AddKeyframe;
                        break;
                    }

                    GUIUtility.hotControl = controlID;
                    StartDrag(lineRect, animation, currentEvent.mousePosition, mouseTime, currentEvent.shift);
                    break;

                case EventType.MouseDrag:
                    if (GUIUtility.hotControl != controlID) return JUFPSTimelineAction.None;

                    if (IsDraggingKeyframe)
                    {
                        HasMovedKeyframe = true;
                        MoveSelectedKeyframes(animation, mouseTime);
                        action = JUFPSTimelineAction.MoveKeyframes;
                    }
                    else if (!currentEvent.shift)
                    {
                        SetTime(mouseTime);
                    }
                    break;

                case EventType.MouseUp:
                    if (GUIUtility.hotControl != controlID) return JUFPSTimelineAction.None;

                    GUIUtility.hotControl = 0;
                    if (IsDraggingKeyframe && !HasMovedKeyframe) Select(animation, SelectedIndex);
                    IsDraggingKeyframe = false;
                    break;

                default:
                    return JUFPSTimelineAction.None;
            }

            currentEvent.Use();
            return action;
        }

        private bool IsFarFromKeyframes(Rect lineRect, JUFPSAnimation animation, float mousePosition)
        {
            return animation.Keyframes.All(keyframe => Mathf.Abs(GetPosition(lineRect, keyframe.Time) - mousePosition) >= MinKeyframeDistance);
        }

        private void StartDrag(Rect lineRect, JUFPSAnimation animation, Vector2 mousePosition, float mouseTime, bool isMultipleSelection)
        {
            int index = animation.Keyframes.FindLastIndex(keyframe => GetKeyframeRect(lineRect, keyframe.Time).Contains(mousePosition));

            IsDraggingKeyframe = index >= 0 && !isMultipleSelection;
            HasMovedKeyframe = false;

            if (isMultipleSelection)
            {
                if (index >= 0) ToggleSelection(animation, index);
                return;
            }

            if (index < 0 && HasLoopEnd(animation) && GetKeyframeRect(lineRect, 1).Contains(mousePosition))
            {
                GUIUtility.hotControl = 0;
                Select(animation, 0);
                return;
            }

            if (index < 0)
            {
                SetTime(mouseTime);
                return;
            }

            // Dragging one of the selected keyframes moves all of them.
            if (IsSelected(index))
            {
                AddToSelection(animation, index);
            }
            else
            {
                Select(animation, index);
            }
        }

        // The last selected keyframe goes to this time and the others keep the distance from it.
        public void MoveSelectedKeyframes(JUFPSAnimation animation, float time)
        {
            JUFPSKeyframe lastKeyframe = GetSelectedKeyframe(animation);
            if (lastKeyframe == null) return;

            List<JUFPSKeyframe> keyframes = GetSelectedKeyframes(animation);
            float movement = Mathf.Clamp(time - lastKeyframe.Time, -keyframes.Min(keyframe => keyframe.Time), 1 - keyframes.Max(keyframe => keyframe.Time));

            Undo.RecordObject(animation, "Move FPS Keyframes");
            foreach (JUFPSKeyframe keyframe in keyframes) keyframe.Time = Mathf.Clamp01(keyframe.Time + movement);
            animation.SortKeyframes();
            EditorUtility.SetDirty(animation);

            SelectKeyframes(animation, keyframes, lastKeyframe);
        }
        #endregion
    }
}

#endif
