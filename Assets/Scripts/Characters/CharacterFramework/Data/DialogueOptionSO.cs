using UnityEngine;

namespace Viva.CharacterFramework
{
    public enum DialogueSensitivity
    {
        Casual,
        Personal
    }

    [CreateAssetMenu(fileName = "Dialogue_New", menuName = "Character Framework/Dialogue Option", order = 16)]
    public sealed class DialogueOptionSO : ScriptableObject
    {
        [SerializeField] private string optionId;
        [SerializeField, TextArea(2, 4)] private string promptText;
        [SerializeField] private DialogueSensitivity sensitivity = DialogueSensitivity.Casual;

        [Header("Requirements")]
        [SerializeField] private AffinityGate gate;

        public string OptionId => optionId;
        public string PromptText => promptText;
        public DialogueSensitivity Sensitivity => sensitivity;
        public AffinityGate Gate => gate;

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrEmpty(optionId))
                optionId = name.Replace("Dialogue_", string.Empty).ToLowerInvariant();
        }
#endif
    }
}