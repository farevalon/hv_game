#nullable enable

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// The HUD's element tree (docs/unity-ui.md, screen 4; styles in UI/Hud/Hud.uss, colours from Theme/tokens.uss):
    /// the legend at the top left (station, score, lives, current case and step, run label), the status at the top
    /// right (distance meter with zone bar, symbol and word; tool in hand; clock) and the tool bar at the bottom
    /// centre. <see cref="Show"/> writes a <see cref="HudModel"/> into it and touches only fields that changed.
    /// Built in code so it can be tested without a scene; display only.
    /// </summary>
    public sealed class HudView
    {
        private readonly Label _header = Text("hud-header", "hud-header");
        private readonly Label _score = Text("hud-score", "hud-muted");
        private readonly Label _hearts = Text("hud-hearts", "hud-hearts");
        private readonly Label _lives = Text("hud-lives", "hud-muted");
        private readonly Label _case = Text("hud-case", "hud-case");
        private readonly Label _step = Text("hud-step", "hud-step");
        private readonly Label _run = Text("hud-run", "hud-run");
        private readonly ZoneBar _bar = new ZoneBar { name = "hud-zone-bar" };
        private readonly Label _distance = Text("hud-distance", "hud-distance");
        private readonly Label _part = Text("hud-part", "hud-muted");
        private readonly Label _zone = Text("hud-zone-word", "hud-zone-word");
        private readonly Label _handTop = Text("hud-hand-top", "hud-hand");
        private readonly Label _handBottom = Text("hud-hand-bottom", "hud-hand");
        private readonly VisualElement _clockBox = new VisualElement { name = "hud-clock-box" };
        private readonly Label _clock = Text("hud-clock", "hud-clock");
        private readonly Label _clockCaption = Text("hud-clock-caption", "hud-clock-caption");
        private readonly List<VisualElement> _slots = new List<VisualElement>();
        private readonly List<Label> _slotLabels = new List<Label>();
        private readonly Label _overflow = Text("hud-tool-overflow", "hud-tool-overflow");
        private string _zoneClass = "";
        private string _patternClass = "";
        private string _clockClass = "";

        /// <summary>Build the tree.</summary>
        public HudView()
        {
            Root = new VisualElement { name = "hud-root", pickingMode = PickingMode.Ignore };
            Root.AddToClassList("hud-root");

            var legend = Box("hud-legend");
            var top = Row("hud-legend-top");
            top.Add(_header);
            top.Add(_score);
            top.Add(_hearts);
            top.Add(_lives);
            legend.Add(top);
            legend.Add(_case);
            legend.Add(_step);
            legend.Add(_run);
            Root.Add(legend);

            var status = Box("hud-status");
            var meter = Row("hud-meter");
            _bar.AddToClassList("zone-bar");
            meter.Add(_bar);
            var readout = new VisualElement { name = "hud-readout", pickingMode = PickingMode.Ignore };
            readout.AddToClassList("hud-readout");
            readout.Add(Text("hud-nearest-title", "hud-title", "Nearest live part"));
            readout.Add(_distance);
            readout.Add(_part);
            readout.Add(_zone);
            meter.Add(readout);
            status.Add(meter);
            status.Add(_handTop);
            status.Add(_handBottom);
            _clockBox.AddToClassList("hud-clock-box");
            _clockBox.pickingMode = PickingMode.Ignore;
            _clockBox.Add(_clock);
            _clockBox.Add(_clockCaption);
            status.Add(_clockBox);
            Root.Add(status);

            var bar = Row("hud-toolbar");
            for (var i = 1; i <= HudFormat.ToolBarSlots; i++)
            {
                var slot = new VisualElement { name = $"hud-slot-{i}", pickingMode = PickingMode.Ignore };
                slot.AddToClassList("hud-slot");
                var number = Text($"hud-slot-{i}-number", "hud-slot-number", i.ToString(System.Globalization.CultureInfo.InvariantCulture));
                var label = Text($"hud-slot-{i}-label", "hud-slot-label");
                slot.Add(number);
                slot.Add(label);
                bar.Add(slot);
                _slots.Add(slot);
                _slotLabels.Add(label);
            }
            bar.Add(_overflow);
            bar.Add(Text("hud-tool-hint", "hud-tool-hint", HudFormat.NextHint));
            Root.Add(bar);
        }

        /// <summary>The HUD's root element (add it to the hud container).</summary>
        public VisualElement Root { get; }

        /// <summary>The model shown last, or null before the first <see cref="Show"/>.</summary>
        public HudModel? Shown { get; private set; }

        /// <summary>Write <paramref name="model"/> into the elements (only the fields that changed).</summary>
        public void Show(HudModel model)
        {
            Shown = model;
            Set(_header, model.Header);
            _header.EnableInClassList("hud-emergency", model.Emergency);
            Set(_score, model.Score);
            Set(_hearts, model.Hearts);
            Set(_lives, model.LivesText);
            Set(_case, model.CaseTitle);
            Set(_step, model.Step);
            Set(_run, model.RunLabel);

            var zone = model.Zone;
            Swap(_bar, ref _patternClass, zone.PatternClass);
            if (_bar.Pattern != zone.Pattern)
            {
                _bar.Pattern = zone.Pattern;
            }
            var zoneClass = zone.ClassName;
            if (zoneClass != _zoneClass)
            {
                foreach (var element in new VisualElement[] { _bar, _distance, _zone })
                {
                    if (_zoneClass.Length > 0)
                    {
                        element.RemoveFromClassList(_zoneClass);
                    }
                    element.AddToClassList(zoneClass);
                }
                _zoneClass = zoneClass;
            }
            Set(_distance, model.Distance);
            Set(_part, model.PartLabel);
            Set(_zone, zone.Text);

            Set(_handTop, model.HandTop);
            Set(_handBottom, model.HandBottom);
            _handBottom.EnableInClassList("hud-hand-held", model.HandTop.Length > 0);

            var clock = model.Clock;
            _clockBox.style.display = clock != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (clock != null)
            {
                Set(_clock, clock.Text);
                Set(_clockCaption, clock.Caption);
                Swap(_clockBox, ref _clockClass, clock.ClassName);
                _clockBox.EnableInClassList("hud-clock-pulse", clock.Outline > 0);
                var width = (float)clock.Outline;
                if (_clockBox.style.borderTopWidth.value != width)
                {
                    _clockBox.style.borderTopWidth = width;
                    _clockBox.style.borderBottomWidth = width;
                    _clockBox.style.borderLeftWidth = width;
                    _clockBox.style.borderRightWidth = width;
                }
            }

            var tools = model.Tools;
            for (var i = 0; i < _slots.Count; i++)
            {
                var slot = tools.Slots[i];
                Set(_slotLabels[i], slot.Label);
                _slots[i].EnableInClassList("hud-slot-held", slot.Held);
                _slots[i].EnableInClassList("hud-slot-empty", slot.Empty);
            }
            Set(_overflow, tools.OverflowText);
            _overflow.style.display = tools.Overflow > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>The slot element of key <paramref name="number"/> (1-9), for tests.</summary>
        public VisualElement Slot(int number) => _slots[number - 1];

        private static void Set(Label label, string text)
        {
            if (label.text != text)
            {
                label.text = text;
            }
        }

        private static void Swap(VisualElement element, ref string current, string next)
        {
            if (current == next)
            {
                return;
            }
            if (current.Length > 0)
            {
                element.RemoveFromClassList(current);
            }
            element.AddToClassList(next);
            current = next;
        }

        private static Label Text(string name, string className, string text = "")
        {
            var label = new Label(text) { name = name, pickingMode = PickingMode.Ignore };
            label.AddToClassList(className);
            return label;
        }

        private static VisualElement Box(string name)
        {
            var box = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            box.AddToClassList("hud-box");
            box.AddToClassList(name);
            return box;
        }

        private static VisualElement Row(string name)
        {
            var row = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            row.AddToClassList(name);
            return row;
        }
    }

    /// <summary>
    /// The zone bar of the distance meter (hud.js <c>drawZoneBar</c>): its background colour comes from the zone class
    /// in Hud.uss; on top it draws the pattern in its USS <c>color</c>: nothing (solid), diagonal hatching (hatch),
    /// cross-hatching (crosshatch) or a dashed outline (dotted), so the states differ without colour too.
    /// </summary>
    public sealed class ZoneBar : VisualElement
    {
        private const float Spacing = 10f;
        private const float LineWidth = 3f;
        private string _pattern = "dotted";

        /// <summary>Create the bar.</summary>
        public ZoneBar()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(_ => MarkDirtyRepaint());
        }

        /// <summary>"solid", "hatch", "crosshatch" or "dotted".</summary>
        public string Pattern
        {
            get => _pattern;
            set
            {
                _pattern = value;
                MarkDirtyRepaint();
            }
        }

        private void Draw(MeshGenerationContext context)
        {
            var rect = contentRect;
            float w = rect.width, h = rect.height;
            if (w <= 0 || h <= 0 || _pattern == "solid")
            {
                return;
            }
            var painter = context.painter2D;
            painter.strokeColor = resolvedStyle.color;
            painter.lineWidth = LineWidth;
            painter.BeginPath();
            if (_pattern == "dotted")
            {
                // Dashes of 3 px every 8 px along the outline (hud.js setLineDash([3, 5])).
                var inset = LineWidth / 2;
                Dashes(painter, new Vector2(inset, inset), new Vector2(w - inset, inset));
                Dashes(painter, new Vector2(w - inset, inset), new Vector2(w - inset, h - inset));
                Dashes(painter, new Vector2(w - inset, h - inset), new Vector2(inset, h - inset));
                Dashes(painter, new Vector2(inset, h - inset), new Vector2(inset, inset));
            }
            else
            {
                // "/" lines: x + y = d, clipped to the rect.
                for (var d = Spacing; d < w + h; d += Spacing)
                {
                    painter.MoveTo(new Vector2(Mathf.Max(0, d - h), d - Mathf.Max(0, d - h)));
                    painter.LineTo(new Vector2(Mathf.Min(d, w), d - Mathf.Min(d, w)));
                }
                if (_pattern == "crosshatch")
                {
                    // "\" lines: x - y = k.
                    for (var k = -h + Spacing; k < w; k += Spacing)
                    {
                        painter.MoveTo(new Vector2(Mathf.Max(0, k), Mathf.Max(0, k) - k));
                        painter.LineTo(new Vector2(Mathf.Min(w, h + k), Mathf.Min(w, h + k) - k));
                    }
                }
            }
            painter.Stroke();
        }

        private static void Dashes(Painter2D painter, Vector2 from, Vector2 to)
        {
            var length = Vector2.Distance(from, to);
            var direction = (to - from) / Mathf.Max(length, 1e-3f);
            for (var s = 0f; s < length; s += 8f)
            {
                painter.MoveTo(from + direction * s);
                painter.LineTo(from + direction * Mathf.Min(s + 3f, length));
            }
        }
    }
}
