using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Convergence.App
{
    /// <summary>The profile-name box, its problem line and the button it enables, shared by Create Profile and
    /// <see cref="ProfileNameScreen"/> (GG-T1344). Enter submits; the button is added by the screen after its own notes.</summary>
    internal sealed class ProfileNameForm
    {
        private readonly string renaming;
        public readonly TextField Field;
        public readonly Label Problem;
        public Button Submit;

        public ProfileNameForm(string fieldName, string problemName, string value, string renaming, VisualElement parent, Action submit)
        {
            this.renaming = renaming;
            Field = ProfileNameScreen.NameField(fieldName, value, parent);
            Field.RegisterValueChangedCallback(_ => Validate());
            Field.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) submit(); });
            Problem = Ui.Para("", parent, "warn");
            Problem.name = problemName;
        }

        public void Validate()
        {
            var why = ProfileNameScreen.Problem(Field.value, renaming);
            // An empty field just waits for typing; only a real problem is spelled out.
            Problem.text = string.IsNullOrWhiteSpace(Field.value) ? "" : why ?? "";
            Ui.SetEnabled(Submit, why == null);
        }

        /// <summary>The trimmed name when it can be used; otherwise the error sound, the problem spelled out, and null.</summary>
        public string Take()
        {
            var name = Field.value?.Trim();
            var why = ProfileNameScreen.Problem(name, renaming);
            if (why == null) return name;
            GameApp.I.Audio.Sfx("ui.error");
            Problem.text = why;
            return null;
        }
    }
}
