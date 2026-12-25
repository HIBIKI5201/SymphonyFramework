using System;
using System.Linq;

using NUnit.Framework;

using SymphonyFramework.Config;

using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SymphonyFramework.Tests
{
    /// <summary> DebugHUDConfigの既定Input Actionを検証する。 </summary>
    public sealed class DebugHUDConfigTests
    {
        /// <summary> 新規ConfigはShift + D + PのTwo Modifier Compositeを持つ。 </summary>
        [Test]
        public void DefaultToggleAction_NewConfig_UsesShiftDPTwoModifierComposite()
        {
            DebugHUDConfig config = ScriptableObject.CreateInstance<DebugHUDConfig>();

            try
            {
                using InputAction action = config.CreateToggleAction();
                InputBinding composite = action.bindings.Single(binding => binding.isComposite);

                Assert.That(composite.path, Is.EqualTo("ButtonWithTwoModifiers"));
                AssertPartPath(action, "Modifier1", "<Keyboard>/shift");
                AssertPartPath(action, "Modifier2", "<Keyboard>/d");
                AssertPartPath(action, "Button", "<Keyboard>/p");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        /// <summary> 新規Configを作り直しても、既定のActionとBindingのIDが変わらない。 </summary>
        [Test]
        public void DefaultToggleAction_CreatedTwice_KeepsSameIds()
        {
            DebugHUDConfig first = ScriptableObject.CreateInstance<DebugHUDConfig>();
            DebugHUDConfig second = ScriptableObject.CreateInstance<DebugHUDConfig>();

            try
            {
                using InputAction firstAction = first.CreateToggleAction();
                using InputAction secondAction = second.CreateToggleAction();

                Assert.That(secondAction.id, Is.EqualTo(firstAction.id));
                Assert.That(
                    secondAction.bindings.Select(binding => binding.id).ToArray(),
                    Is.EqualTo(firstAction.bindings.Select(binding => binding.id).ToArray()));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(first);
                UnityEngine.Object.DestroyImmediate(second);
            }
        }

        /// <summary> Runtime読取後のSerializedProperty変更を再構築してBindingとIDを維持する。 </summary>
        [Test]
        public void RebuildToggleAction_AfterSerializedBindingChange_PreservesBindingsAndId()
        {
            DebugHUDConfig config = ScriptableObject.CreateInstance<DebugHUDConfig>();

            try
            {
                using InputAction originalAction = config.CreateToggleAction();
                Assert.That(originalAction.bindings.Count, Is.EqualTo(4));

                SerializedObject serializedObject = new(config);
                SerializedProperty bindings = serializedObject
                    .FindProperty("_toggleAction")
                    .FindPropertyRelative("m_SingletonActionBindings");
                bindings.GetArrayElementAtIndex(3)
                    .FindPropertyRelative("m_Path")
                    .stringValue = "<Gamepad>/buttonSouth";
                serializedObject.ApplyModifiedPropertiesWithoutUndo();

                config.RebuildToggleActionSerializationState();

                using InputAction rebuiltAction = config.CreateToggleAction();
                Assert.That(rebuiltAction.id, Is.EqualTo(originalAction.id));
                Assert.That(rebuiltAction.bindings.Count, Is.EqualTo(4));
                Assert.That(rebuiltAction.bindings[3].path, Is.EqualTo("<Gamepad>/buttonSouth"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        /// <summary> 再構築後も既定Compositeのpartを維持する。 </summary>
        [Test]
        public void RebuildToggleAction_DefaultComposite_PreservesCompositeParts()
        {
            DebugHUDConfig config = ScriptableObject.CreateInstance<DebugHUDConfig>();

            try
            {
                config.RebuildToggleActionSerializationState();

                using InputAction action = config.CreateToggleAction();
                Assert.That(action.bindings.Single(binding => binding.isComposite).path,
                    Is.EqualTo("ButtonWithTwoModifiers"));
                AssertPartPath(action, "Modifier1", "<Keyboard>/shift");
                AssertPartPath(action, "Modifier2", "<Keyboard>/d");
                AssertPartPath(action, "Button", "<Keyboard>/p");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        /// <summary> 受け取った複製を変更や破棄しても、設定が持つActionは変わらない。 </summary>
        [Test]
        public void CreateToggleAction_ModifiedCopy_DoesNotChangeConfig()
        {
            DebugHUDConfig config = ScriptableObject.CreateInstance<DebugHUDConfig>();

            try
            {
                using (InputAction modified = config.CreateToggleAction())
                {
                    modified.AddBinding("<Gamepad>/buttonSouth");
                    modified.Enable();
                }

                using InputAction action = config.CreateToggleAction();
                Assert.That(action.bindings.Count, Is.EqualTo(4));
                Assert.That(action.enabled, Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        /// <summary> Compositeの指定partが期待するControl pathを持つことを確認する。 </summary>
        private static void AssertPartPath(InputAction action, string partName, string expectedPath)
        {
            InputBinding binding = action.bindings.Single(candidate =>
                candidate.isPartOfComposite &&
                string.Equals(candidate.name, partName, StringComparison.OrdinalIgnoreCase));

            Assert.That(binding.path, Is.EqualTo(expectedPath));
        }
    }
}
