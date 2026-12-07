#nullable enable
using System;
using System.Globalization;
using System.Text;
using evt;
using m2d;
using nel;
using XX;

namespace CradleLoader.Map.Scripts
{
    /// <summary>
    /// Arguments of a map event handler. Valid only while the handler runs; calling <see cref="Run"/> after the handler returns throws <see cref="InvalidOperationException"/>.
    /// </summary>
    public sealed class MapEventContext
    {
        readonly StringBuilder script = new StringBuilder();
        bool finished;

        internal MapEventContext(string mapKey, MapEventTrigger trigger, string? lpKey, Map2d? map)
        {
            MapKey = mapKey;
            Trigger = trigger;
            LpKey = lpKey;
            Map = map;
        }

        /// <summary>Map key.</summary>
        public string MapKey { get; }

        /// <summary>Trigger.</summary>
        public MapEventTrigger Trigger { get; }

        /// <summary>Key of the triggering marker; null for <see cref="MapEventTrigger.Enter"/>.</summary>
        public string? LpKey { get; }

        /// <summary>The current map; null if unavailable.</summary>
        public Map2d? Map { get; }

        /// <summary>
        /// Appends vanilla event command text. After the handler returns, the text of all <see cref="Run"/> calls is joined in call order and run as one event.
        /// If the handler throws, the appended text is not run.
        /// </summary>
        /// <param name="script">Vanilla event commands; may span several lines. For example <c>"MSG mymod_sign_text"</c>.</param>
        /// <exception cref="ArgumentNullException"><paramref name="script"/> is null.</exception>
        /// <exception cref="InvalidOperationException">The handler has already returned.</exception>
        public void Run(string script)
        {
            if (script == null) throw new ArgumentNullException(nameof(script));
            if (finished) throw new InvalidOperationException("MapEventContext.Run was called after the handler returned.");
            this.script.Append(script).Append('\n');
        }

        /// <summary>
        /// Reads a number from the current event variable container (<c>EV.getVariableContainer()</c>). Returns 0 if undefined or not a number.
        /// </summary>
        /// <param name="name">Variable name, without <c>$</c>.</param>
        public int GetVariable(string name)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("Variable name is empty.", nameof(name));
            return X.NmI(EV.getVariableContainer().Get(name), 0);
        }

        /// <summary>Writes an event variable, in the same container <see cref="GetVariable"/> uses.</summary>
        /// <param name="name">Variable name, without <c>$</c>.</param>
        /// <param name="value">Value to write.</param>
        public void SetVariable(string name, int value)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("Variable name is empty.", nameof(name));
            EV.getVariableContainer().define(name, value.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// Reads a story flag (vanilla SF, <c>COOK.getSF</c>), the same table as <c>CLAPI.Game.Progress.GetStoryFlag</c>. The key is used as is; a mod prefix is recommended, e.g. <c>MYMOD_door_opened</c>.
        /// </summary>
        public int GetStoryFlag(string key)
        {
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("Story flag key is empty.", nameof(key));
            return COOK.getSF(key);
        }

        /// <summary>
        /// Writes a story flag (vanilla SF, <c>COOK.setSF</c>), the same table as <c>CLAPI.Game.Progress.SetStoryFlag</c>. The value must be between 0 and 255; otherwise it throws and nothing is written.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is not between 0 and 255.</exception>
        public void SetStoryFlag(string key, int value)
        {
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("Story flag key is empty.", nameof(key));
            if (value < 0 || value > 255) throw new ArgumentOutOfRangeException(nameof(value), value, "Story flags are stored as bytes; the value must be 0 to 255.");
            COOK.setSF(key, value);
        }

        /// <summary>Ends appending and returns the joined script. <see cref="Run"/> throws afterwards.</summary>
        internal string Finish()
        {
            finished = true;
            return script.ToString();
        }
    }
}
