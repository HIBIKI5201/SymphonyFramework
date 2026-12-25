#if UNITY_EDITOR || DEVELOPMENT_BUILD || SymphonyDebug
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Profiling;

namespace SymphonyFramework.Debugger
{
    /// <summary>
    ///     フレーム統計と任意のデバッグ文字列を画面上へ描画する。
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    internal sealed class HUDDrawer : MonoBehaviour
    {
        #region 外部向けAPI

        /// <summary>
        ///     表示の更新ごとに評価する文字列生成処理を追加する。次のフレームで表示へ反映する。
        /// </summary>
        /// <param name="func"> 表示文字列を返す処理。 </param>
        public void Add(Func<string> func)
        {
            _extraTexts.Add(func);
            _refreshWaitTime = 0f;
        }

        /// <summary>
        ///     HUDから文字列生成処理を削除する。次のフレームで表示へ反映する。
        /// </summary>
        /// <param name="func"> 削除する文字列生成処理。 </param>
        public void Remove(Func<string> func)
        {
            _extraTexts.Remove(func);
            _refreshWaitTime = 0f;
        }

        /// <summary> 現在登録されている追加テキストの数。 </summary>
        internal int RegisteredTextCount => _extraTexts.Count;

        #endregion

        #region 内部処理

        /// <summary> 表示を作り直す間隔（秒）。HUD自身の割り当てが、計測値を歪めないようにする。 </summary>
        private const float REFRESH_INTERVAL = 0.1f;

        private readonly List<Func<string>> _extraTexts = new();
        private readonly StringBuilder _textBuilder = new();

        private float _deltaTime;
        private float _refreshWaitTime;
        private string _displayText = string.Empty;
        private Rect _rect;
        private GUIStyle _style;

        /// <summary>
        ///     現在の画面サイズに合わせてHUDの表示領域とスタイルを生成する。
        /// </summary>
        private void Awake()
        {
            // 初期化時点の画面サイズを基準に、HUDが左上から画面全体を使える領域を確保する。
            int w = Screen.width, h = Screen.height;
            Rect rect = new(10, 10, w, h);

            // 解像度に比例する文字サイズで、端末ごとの可読性を揃える。
            GUIStyle style = new();
            style.alignment = TextAnchor.UpperLeft;
            style.fontSize = h * 1 / 50;
            style.normal.textColor = Color.white;

            _rect = rect;
            _style = style;
        }

        /// <summary>
        ///     フレーム時間を計測し、一定間隔で表示内容を更新する。
        /// </summary>
        private void Update()
        {
            // Pause中も計測を止めず、急なフレーム時間の揺れを平滑化する。
            _deltaTime += (Time.unscaledDeltaTime - _deltaTime) * 0.1f;

            _refreshWaitTime -= Time.unscaledDeltaTime;
            if (0f < _refreshWaitTime) { return; }

            _refreshWaitTime = REFRESH_INTERVAL;
            _displayText = BuildDisplayText();
        }

        /// <summary>
        ///     構築済みのHUD文字列を画面へ描画する。
        /// </summary>
        private void OnGUI()
        {
            GUI.Label(_rect, _displayText, _style);
        }

        /// <summary>
        ///     フレーム統計と、登録された文字列を登録順に並べた表示文字列を作る。
        /// </summary>
        /// <returns> 表示文字列。 </returns>
        private string BuildDisplayText()
        {
            _textBuilder.Clear();
            HUDTextWriter.AppendFrameRate(_textBuilder, _deltaTime);

            // managed領域とUnity全体の割当・予約量を並べ、メモリ増加の由来を比較できるようにする。
            HUDTextWriter.AppendMemory(_textBuilder, "Mono Memory", Profiler.GetMonoUsedSizeLong());
            HUDTextWriter.AppendMemory(_textBuilder, "Total Allocated", Profiler.GetTotalAllocatedMemoryLong());
            HUDTextWriter.AppendMemory(_textBuilder, "Total Reserved", Profiler.GetTotalReservedMemoryLong());

            foreach (Func<string> textFunc in _extraTexts) { _textBuilder.AppendLine(textFunc()); }

            return _textBuilder.ToString();
        }

        #endregion
    }
}
#endif
