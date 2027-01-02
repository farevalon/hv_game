#nullable enable

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// A field that opens a list to choose from (T-435), in the panels' own look: Unity's DropdownField opens its list at the root of the window,
    /// outside the light colours. The list lies over the whole dialog, never inside the scrolling part. Mouse, a free remote pointer (plain clicks),
    /// arrow keys and Enter; Esc or a click elsewhere closes it.
    /// </summary>
    internal sealed class DropList : Button
    {
        private const float RowHeight = 30, Padding = 4;

        private static DropList? _open;
        private static int _closedFrame = -1;

        private readonly Label _text;
        private readonly string _prefix;
        private readonly IReadOnlyList<(string Name, string Text)> _choices;
        private readonly Action<int> _picked;
        private readonly List<OptionsBox.Option> _rows = new List<OptionsBox.Option>();
        private VisualElement? _over;
        private int _chosen;

        /// <summary>The closed list; the rows are named <paramref name="name"/> and the choice's name, "weather-snow".</summary>
        public DropList(string name, string prefix, string hint, IReadOnlyList<(string Name, string Text)> choices, int chosen, Action<int> picked)
        {
            (this.name, _prefix, _choices, _picked, tooltip) = (name, prefix, choices, picked, hint);
            ClearClassList();
            AddToClassList("dt-list-field");
            _text = Dt.Text("", Dt.Small, wrap: false).In(this, "dt-grow");
            Dt.Box("dt-list-arrow").In(this).generateVisualContent += Arrow;
            Chosen = chosen;
            clicked += Open;
            RegisterCallback<DetachFromPanelEvent>(_ => Close(false));
        }

        /// <summary>The place of the choice shown.</summary>
        public int Chosen
        {
            get => _chosen;
            private set
            {
                _chosen = value;
                Dt.Set(_text, _prefix + _choices[value].Text);
            }
        }

        /// <summary>The words on the closed field.</summary>
        public string Shown => _text.text;

        /// <summary>The list is open.</summary>
        public bool IsOpen => _over != null;

        /// <summary>Esc: closes an open list and nothing else. True too in the frame in which the list closed itself: one press arrives twice.</summary>
        public static bool TakesEscape()
        {
            _open?.Close(true);
            return _closedFrame == Time.frameCount;
        }

        private void Open()
        {
            VisualElement? layer = parent;
            while (layer != null && !layer.ClassListContains("dt-center"))
            {
                layer = layer.parent;
            }
            if (IsOpen || layer == null)
            {
                return;
            }
            _open?.Close(false);
            _open = this;
            _over = new VisualElement { name = name + "-over" }.In(layer, "dt-layer"); // takes the clicks beside the list
            var over = _over;
            over.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.target == over)
                {
                    Close(true);
                    e.StopPropagation();
                }
            });
            over.RegisterCallback<NavigationMoveEvent>(Move, TrickleDown.TrickleDown);
            over.RegisterCallback<NavigationCancelEvent>(e =>
            {
                Close(true);
                e.StopPropagation();
            }, TrickleDown.TrickleDown);
            var list = new VisualElement { name = name + "-list" }.In(over, "dt-panel dt-list");
            _rows.Clear();
            for (var i = 0; i < _choices.Count; i++)
            {
                var index = i;
                _rows.Add(new OptionsBox.Option(_choices[i].Text, round: true, () => Pick(index)) { name = $"{name}-{_choices[i].Name}", On = i == _chosen }
                    .In(list, "dt-list-row"));
            }
            ListHold? down = null, across = null;
            void Place()
            {
                var (field, window) = (over.WorldToLocal(worldBound), layer.contentRect);
                var height = list.layout.height > 0 ? list.layout.height : _rows.Count * RowHeight + 2 * Padding;
                var width = Mathf.Max(field.width, list.layout.width > 0 ? list.layout.width : 0);
                var (y, x) = (ListPlace.Down(field.yMin, field.yMax, height, window.height, down), ListPlace.Across(field.xMin, width, window.width, across));
                (down, across) = (y.Hold, x.Hold);
                list.style.minWidth = field.width;
                (list.style.top, list.style.bottom) = Edges(y);
                (list.style.left, list.style.right) = Edges(x);
            }
            Place();
            list.RegisterCallback<GeometryChangedEvent>(_ => Place());
            over.RegisterCallback<GeometryChangedEvent>(_ => Place()); // the window changed
            _rows[_chosen].schedule.Execute(() =>
            {
                if (_over == over)
                {
                    _rows[_chosen].Focus(); // a new element takes no focus before its layout
                }
            });
        }

        // The edge that holds the list, and the other one free.
        private static (StyleLength First, StyleLength Last) Edges(ListPlace place) =>
            place.AtEnd ? (StyleKeyword.Auto, place.Distance) : (place.Distance, StyleKeyword.Auto);

        private void Pick(int index)
        {
            Close(true);
            if (index != _chosen)
            {
                Chosen = index;
                _picked(index);
            }
        }

        // The arrows go through the rows and stay in the list.
        private void Move(NavigationMoveEvent e)
        {
            var by = e.direction switch
            {
                NavigationMoveEvent.Direction.Down => 1,
                NavigationMoveEvent.Direction.Next => 1,
                NavigationMoveEvent.Direction.Up => -1,
                NavigationMoveEvent.Direction.Previous => -1,
                _ => 0,
            };
            var now = _rows.FindIndex(r => r == focusController?.focusedElement);
            _rows[now < 0 ? _chosen : (now + by + _rows.Count) % _rows.Count].Focus();
            e.StopPropagation();
            focusController?.IgnoreEvent(e);
        }

        private void Close(bool focus)
        {
            if (_over == null)
            {
                return;
            }
            var over = _over;
            _over = null;
            if (_open == this)
            {
                _open = null;
            }
            _closedFrame = Time.frameCount;
            over.RemoveFromHierarchy();
            if (focus)
            {
                Focus();
            }
        }

        private static void Arrow(MeshGenerationContext context)
        {
            var (box, painter) = (context.visualElement.contentRect, context.painter2D);
            painter.fillColor = context.visualElement.resolvedStyle.color;
            painter.BeginPath();
            painter.MoveTo(new Vector2(box.xMin, box.yMin));
            painter.LineTo(new Vector2(box.xMax, box.yMin));
            painter.LineTo(new Vector2(box.center.x, box.yMax));
            painter.ClosePath();
            painter.Fill();
        }
    }
}
