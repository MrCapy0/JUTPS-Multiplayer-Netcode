#if UNITY_EDITOR

using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace JUTPSEditor
{
    public static class JUModuleRemovalUtility
    {
        private const string UndoName = "Remove Disabled Scripts";

        public static void RemoveDisabledModules(GameObject root, List<JUComponentModule> modules, JUModuleCategory? category, JUProfileReport report)
        {
            foreach (JUComponentModule module in modules)
            {
                if (module.Enabled || module.IsLocked || (category.HasValue && module.Category != category.Value)) continue;

                Type componentType = JUCharacterProfileSerializer.ResolveComponentType(module.ComponentTypeName);
                if (componentType == null) continue;

                foreach (Component component in root.GetComponentsInChildren(componentType, true))
                {
                    if (component.GetType() == componentType) RemoveComponent(component, module, report);
                }
            }
        }

        private static void RemoveComponent(Component component, JUComponentModule module, JUProfileReport report)
        {
            Component dependentComponent = FindDependentComponent(component);

            if (dependentComponent != null)
            {
                report.Warnings.Add($"{module.DisplayName} was kept on '{component.name}' because {dependentComponent.GetType().Name} needs it.");
                return;
            }

            Undo.DestroyObjectImmediate(component);
            report.RemovedComponentCount++;
        }

        private static Component FindDependentComponent(Component component)
        {
            foreach (Component otherComponent in component.GetComponents<Component>())
            {
                if (otherComponent == null || otherComponent == component) continue;

                foreach (RequireComponent requirement in otherComponent.GetType().GetCustomAttributes(typeof(RequireComponent), true))
                {
                    if (IsOnlyRequiredComponent(requirement.m_Type0, component) || IsOnlyRequiredComponent(requirement.m_Type1, component) || IsOnlyRequiredComponent(requirement.m_Type2, component))
                    {
                        return otherComponent;
                    }
                }
            }

            return null;
        }

        private static bool IsOnlyRequiredComponent(Type requiredType, Component component)
        {
            if (requiredType == null || !requiredType.IsInstanceOfType(component)) return false;

            foreach (Component sameTypeComponent in component.GetComponents(requiredType))
            {
                if (sameTypeComponent != component) return false;
            }

            return true;
        }
    }
}

#endif
