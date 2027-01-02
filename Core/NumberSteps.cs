using System;

namespace RebalancedCrests.Core
{
    /// <summary>
    /// The values a ranged number can be set to: a grid from 'min', clamped to the range. A value off the grid (e.g.
    /// typed into the config file) moves to the next grid value.
    /// </summary>
    internal sealed class NumberSteps
    {
        private const int MaxSteps = 30;
        private const float Epsilon = 0.0001f;
        private static readonly float[] NiceSteps = { 0.01f, 0.02f, 0.05f, 0.1f, 0.2f, 0.25f, 0.5f, 1f, 2f, 5f, 10f };

        private readonly float _min;
        private readonly float _max;
        private readonly float _step;

        /// <summary>
        /// Uses the smallest round step that needs at most 30 steps for the range.
        /// </summary>
        internal NumberSteps(float min, float max)
            : this(min, max, Array.Find(NiceSteps, step => (max - min) / step <= MaxSteps + Epsilon))
        {
        }

        internal NumberSteps(float min, float max, float step)
        {
            _min = min;
            _max = max;
            _step = step > 0f ? step : (max - min) / MaxSteps;
        }

        internal bool Contains(float value) => value >= _min - Epsilon && value <= _max + Epsilon;

        /// <summary>
        /// The next grid value below (-1) or above (1). The value itself at the end of the range.
        /// </summary>
        internal float Next(float value, int direction)
        {
            var index = (value - _min) / _step;
            var next = At(direction > 0 ? (float)Math.Floor(index + Epsilon) + 1f : (float)Math.Ceiling(index - Epsilon) - 1f);
            return Math.Abs(next - value) < Epsilon ? value : next;
        }

        /// <summary>
        /// The grid value closest to a share of the range (0 to 1).
        /// </summary>
        internal float Nearest(float share)
        {
            return share >= 1f ? _max : At((float)Math.Round(share * (_max - _min) / _step));
        }

        /// <summary>
        /// Where a value lies in the range, from 0 to 1.
        /// </summary>
        internal float Share(float value) => Math.Min(1f, Math.Max(0f, (value - _min) / (_max - _min)));

        private float At(float index) => (float)Math.Round(Math.Min(_max, Math.Max(_min, _min + index * _step)), 4);
    }
}
