using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Deprem.Learning
{
    // A grid of hour chips: every option is visible and one tap picks it, unlike a desktop drop-down.
    public sealed class LearningHourPicker : VisualElement
    {
        private int selected;
        public event Action<int> changed;

        public LearningHourPicker(int firstHour, int lastHour, int hour)
        {
            AddToClassList("hour-picker");
            for (int h = firstHour; h <= lastHour; h++)
            {
                int position = h - firstHour;
                var chip = new Button(() => index = position) { text = h.ToString("00") + ":00", name = "Hour_" + h, enableRichText = false };
                chip.AddToClassList("hour-chip");
                Add(chip);
            }
            selected = Mathf.Clamp(hour - firstHour, 0, childCount - 1);
            Mark();
        }

        public string value => ((Button)this[selected]).text;

        // Lower-case like the UI Toolkit fields it replaces, so callers read the same.
        public int index
        {
            get => selected;
            set
            {
                int next = Mathf.Clamp(value, 0, childCount - 1);
                if (next == selected) return;
                selected = next; Mark();
                changed?.Invoke(selected);
            }
        }

        private void Mark()
        {
            for (int i = 0; i < childCount; i++) this[i].EnableInClassList("hour-selected", i == selected);
        }
    }
}
