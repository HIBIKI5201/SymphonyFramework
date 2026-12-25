using UnityEngine;
using UnityEngine.InputSystem;

namespace SymphonyFramework.Config
{
    /// <summary>
    ///     Debug HUDの表示切り替えに使用するInput Actionを保持する。
    /// </summary>
    /// <remarks>
    ///     利用側コードへ設定型を公開せず、Project Settingsからだけ編集する。
    /// </remarks>
    internal sealed class DebugHUDConfig : ScriptableObject
    {
        #region 外部向けAPI

        /// <summary>
        ///     HUDの表示と非表示を切り替えるInput Actionの複製を生成する。
        /// </summary>
        /// <remarks> 設定アセットが持つ実体は渡さない。有効化や破棄で、共有の設定を汚さないためである。 </remarks>
        /// <returns> 呼び出し側が所有し、破棄するInput Action。設定が無い場合はnull。 </returns>
        internal InputAction CreateToggleAction() =>
            _toggleAction == null ? null : Duplicate(_toggleAction);

        /// <summary>
        ///     Shift + D + Pを既定Bindingに持つInput Actionを生成する。
        /// </summary>
        /// <returns> 呼び出し側が所有する新しいInput Action。 </returns>
        internal static InputAction CreateDefaultToggleAction()
        {
            // CompositeSyntax.With は内部で InputSystem.manager を参照するため、Input System の初期化前に呼ぶと
            // NullReferenceException になる。このメソッドは設定アセットの OnEnable からも呼ばれ、Domain Reload 直後は
            // Input System より先に実行されることがあるため、Binding 構造体を直接追加する。
            // 未有効化の新規 Action への AddBinding は InputSystem.manager を参照しない。
            InputAction action = new("Toggle Debug HUD", InputActionType.Button);
            action.AddBinding(new InputBinding
            {
                id = new global::System.Guid(DEFAULT_COMPOSITE_BINDING_ID),
                name = "ButtonWithTwoModifiers",
                path = "ButtonWithTwoModifiers",
                isComposite = true,
            });
            AddCompositePart(action, DEFAULT_MODIFIER1_BINDING_ID, "Modifier1", "<Keyboard>/shift");
            AddCompositePart(action, DEFAULT_MODIFIER2_BINDING_ID, "Modifier2", "<Keyboard>/d");
            AddCompositePart(action, DEFAULT_BUTTON_BINDING_ID, "Button", "<Keyboard>/p");

            // Action本体のIDも固定化し、再生成時の不要なYAML差分・コンフリクトを防ぐ。
            string serialized = JsonUtility.ToJson(action);
            string fixedIdJson = serialized.Replace(
                $"\"m_Id\":\"{action.id}\"",
                $"\"m_Id\":\"{DEFAULT_ACTION_ID}\"");
            InputAction deterministicAction = JsonUtility.FromJson<InputAction>(fixedIdJson);
            if (deterministicAction != null)
            {
                action.Dispose();
                return deterministicAction;
            }

            return action;
        }

        /// <summary>
        ///     シリアライズ済みActionを再構築し、古い内部ActionMapキャッシュを破棄する。
        /// </summary>
        /// <remarks>
        ///     Domain Reload無効時にSerializedObjectからBinding配列を変更すると、Input Systemが
        ///     非シリアライズで保持するActionMapだけが旧配列を参照し続けるため、保存直後に呼ぶ。
        /// </remarks>
        internal void RebuildToggleActionSerializationState()
        {
            if (_toggleAction == null) { return; }

            InputAction rebuiltAction = Duplicate(_toggleAction);
            if (rebuiltAction == null)
            {
                throw new global::System.InvalidOperationException(
                    "Debug HUDのInput Actionを再構築できませんでした。");
            }

            _toggleAction.Dispose();
            _toggleAction = rebuiltAction;
        }

        #endregion

        #region 内部処理

        private const string DEFAULT_ACTION_ID = "8a1c3f4e-7b2d-4c9a-9e1f-0d6b2a4c8e10";
        private const string DEFAULT_COMPOSITE_BINDING_ID = "8a1c3f4e-7b2d-4c9a-9e1f-0d6b2a4c8e11";
        private const string DEFAULT_MODIFIER1_BINDING_ID = "8a1c3f4e-7b2d-4c9a-9e1f-0d6b2a4c8e12";
        private const string DEFAULT_MODIFIER2_BINDING_ID = "8a1c3f4e-7b2d-4c9a-9e1f-0d6b2a4c8e13";
        private const string DEFAULT_BUTTON_BINDING_ID = "8a1c3f4e-7b2d-4c9a-9e1f-0d6b2a4c8e14";

        /// <summary>
        ///     Input System の初期化状態に依存せず、Composite の part Binding を追加する。
        /// </summary>
        /// <param name="action"> part を追加する Input Action。 </param>
        /// <param name="bindingId"> 固定する Binding ID。 </param>
        /// <param name="partName"> Composite の part 名。 </param>
        /// <param name="path"> part が参照する Control path。 </param>
        private static void AddCompositePart(InputAction action, string bindingId, string partName, string path)
        {
            action.AddBinding(new InputBinding
            {
                id = new global::System.Guid(bindingId),
                name = partName,
                path = path,
                isPartOfComposite = true,
            });
        }

        /// <summary>
        ///     IDとBindingを保った、独立したInput Actionを生成する。
        /// </summary>
        /// <param name="action"> 複製元。 </param>
        /// <returns> 複製したInput Action。 </returns>
        private static InputAction Duplicate(InputAction action) =>
            JsonUtility.FromJson<InputAction>(JsonUtility.ToJson(action));

        [SerializeField, Tooltip("Debug HUDの表示と非表示を切り替えるInput Action。")]
        private InputAction _toggleAction;

        /// <summary> 新しく作られた設定にだけ、既定のInput Actionを与える。 </summary>
        /// <remarks>
        ///     フィールド初期化子で作ると、既存のアセットを読み込むたびに使われないActionが生まれる。
        ///     既定のActionは必ず名前を持つため、名前もBindingも無いものを未設定とみなす。
        /// </remarks>
        private void OnEnable()
        {
            if (_toggleAction != null
                && (!string.IsNullOrEmpty(_toggleAction.name) || 0 < _toggleAction.bindings.Count))
            {
                return;
            }

            _toggleAction = CreateDefaultToggleAction();
        }

        /// <summary> Inspectorから初期値へ戻す操作で、既定のInput Actionへ戻す。 </summary>
        private void Reset()
        {
            _toggleAction?.Dispose();
            _toggleAction = CreateDefaultToggleAction();
        }

        /// <summary> 設定の破棄とアセンブリの再読み込みで、Input Actionが持つ実行時の状態を解放する。 </summary>
        private void OnDisable() => _toggleAction?.Dispose();

        #endregion
    }
}
