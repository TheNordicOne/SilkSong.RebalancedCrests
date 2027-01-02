using System.Globalization;
using Silksong.ModMenu.Elements;
using Silksong.ModMenu.Models;
using RebalancedCrests.Menu;

namespace RebalancedCrests.Core
{
    /// <summary>
    /// ModMenu choice model for a ranged float: left/right step along <see cref="NumberSteps"/>.
    /// </summary>
    internal sealed class FloatStepChoiceModel : AbstractValueModel<float>, IChoiceModel<float>
    {
        private readonly NumberSteps _steps;
        private float _value;

        internal FloatStepChoiceModel(float min, float max)
        {
            _steps = new NumberSteps(min, max);
            _value = min;
        }

        public override float GetValue() => _value;

        public override bool SetValue(float value)
        {
            if (!_steps.Contains(value))
            {
                return false;
            }

            if (_value != value)
            {
                _value = value;
                InvokeOnValueChanged();
            }

            return true;
        }

        public bool MoveLeft() => Move(-1);

        public bool MoveRight() => Move(1);

        public override LocalizedText DisplayString() => _value.ToString("0.###", CultureInfo.InvariantCulture);

        private bool Move(int direction)
        {
            var value = _steps.Next(_value, direction);
            return value != _value && SetValue(value);
        }
    }
}
