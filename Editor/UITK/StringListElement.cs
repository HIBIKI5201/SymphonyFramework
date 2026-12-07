using System;
using System.Collections.Generic;

using UnityEngine.UIElements;

namespace SymphonyFramework.Editor
{
    /// <summary>
    ///     文字列の一覧を、行ごとの入力欄と追加・削除ボタンで編集する要素。
    /// </summary>
    /// <remarks>
    ///     編集対象の一覧を直接書き換え、変更のたびに <see cref="OnChanged" /> を通知する。
    ///     保存の契機は呼び出し側が決める。
    /// </remarks>
    internal sealed class StringListElement : VisualElement
    {
        #region 外部向けAPI

        /// <summary>
        ///     編集する一覧を指定して要素を作る。
        /// </summary>
        /// <param name="values"> 編集する一覧。この要素が直接書き換える。 </param>
        /// <param name="addLabel"> 追加ボタンの文字列。 </param>
        /// <param name="emptyMessage"> 一覧が空のときの表示。nullなら何も出さない。 </param>
        /// <param name="describe"> 行の右に添える補足を返す処理。nullなら補足を出さない。 </param>
        /// <param name="rowLabel"> 行の左に添えるラベルを返す処理。nullならラベルを出さない。 </param>
        internal StringListElement(
            List<string> values,
            string addLabel = "追加",
            string emptyMessage = null,
            Func<string, string> describe = null,
            Func<int, string> rowLabel = null)
        {
            _values = values ?? throw new ArgumentNullException(nameof(values));
            _emptyMessage = emptyMessage;
            _describe = describe;
            _rowLabel = rowLabel;

            AddToClassList("symphony-string-list");
            _rows = new VisualElement();
            Add(_rows);

            Button addButton = SymphonyTheme.CreateButton(addLabel, AddRow);
            addButton.name = ADD_BUTTON_NAME;
            addButton.AddToClassList("symphony-string-list__add");
            Add(addButton);

            Refresh();
        }

        /// <summary> 一覧が変わったときに通知する。 </summary>
        internal event Action OnChanged;

        /// <summary> 追加ボタンの要素名。 </summary>
        internal const string ADD_BUTTON_NAME = "string-list-add";

        /// <summary>
        ///     一覧の現在値から行を作り直す。
        /// </summary>
        internal void Refresh()
        {
            _rows.Clear();
            for (int i = 0; i < _values.Count; i++)
            {
                _rows.Add(CreateRow(i));
            }

            if (_values.Count == 0 && !string.IsNullOrEmpty(_emptyMessage))
            {
                _rows.Add(SymphonyTheme.CreateHelp(_emptyMessage));
            }
        }

        /// <summary>
        ///     空の行を末尾へ追加する。
        /// </summary>
        internal void AddRow()
        {
            _values.Add(string.Empty);
            Refresh();
            OnChanged?.Invoke();
        }

        /// <summary>
        ///     指定位置の行を削除する。範囲外なら何もしない。
        /// </summary>
        /// <param name="index"> 削除する行の位置。 </param>
        internal void RemoveRow(int index)
        {
            if (index < 0 || _values.Count <= index) { return; }

            _values.RemoveAt(index);
            Refresh();
            OnChanged?.Invoke();
        }

        #endregion

        #region 内部処理

        private readonly List<string> _values;
        private readonly string _emptyMessage;
        private readonly Func<string, string> _describe;
        private readonly Func<int, string> _rowLabel;
        private readonly VisualElement _rows;

        /// <summary>
        ///     1行分の入力欄と削除ボタンを作る。
        /// </summary>
        private VisualElement CreateRow(int index)
        {
            VisualElement row = new();
            row.AddToClassList("symphony-string-list__row");

            TextField field = new(_rowLabel?.Invoke(index)) { value = _values[index] };
            field.AddToClassList("symphony-string-list__field");
            row.Add(field);

            Label description = null;
            if (_describe != null)
            {
                description = new Label(_describe(_values[index]));
                description.AddToClassList("symphony-row__description");
                description.AddToClassList("symphony-string-list__description");
                row.Add(description);
            }

            // 入力中に行を作り直すとフォーカスが外れるため、値と補足だけを更新する。
            field.RegisterValueChangedCallback(evt =>
            {
                _values[index] = evt.newValue;
                if (description != null) { description.text = _describe(evt.newValue); }

                OnChanged?.Invoke();
            });

            Button removeButton = SymphonyTheme.CreateButton("－", () => RemoveRow(index));
            removeButton.AddToClassList("symphony-string-list__remove");
            row.Add(removeButton);

            return row;
        }

        #endregion
    }
}
