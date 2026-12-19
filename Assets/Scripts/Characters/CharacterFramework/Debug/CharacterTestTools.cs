#if UNITY_EDITOR
using NaughtyAttributes;
using UnityEngine;

namespace Viva.CharacterFramework
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterBrain))]
    public class CharacterTestTools : MonoBehaviour
    {
        [Header("Targets")]
        [SerializeField] private Transform player;
        [SerializeField] private Transform testPoint;

        [Header("Live Status")]
        [SerializeField, OnValueChanged(nameof(RefreshStatsNow))] private bool liveStats = true;
        [SerializeField, ReadOnly] private string behaviorNow = "-";
        [SerializeField, ReadOnly] private string commandNow = "-";
        [SerializeField, OnValueChanged(nameof(ForceRagdollChanged))] private bool forceRagdoll;
        [SerializeField, ReadOnly] private bool ragdolledNow;
        [SerializeField, ReadOnly] private string affinityNow = "-";
        [SerializeField, ReadOnly] private string moodNow = "-";
        [SerializeField, ReadOnly] private string needsNow = "-";
        [SerializeField, ReadOnly] private string lastResult = "-";

        [SerializeField] private float refreshInterval = 0.25f;
        [SerializeField] private CharacterBrain brain;
        private float nextStatsTime;

        private Transform Player => player != null ? player : brain != null ? brain.PlayerTransform : null;

        public Transform TestPoint { set => testPoint = value; }

        private void Awake()
        {
            brain = GetComponent<CharacterBrain>();
        }

        private void Update()
        {
            if (!liveStats || brain == null || Time.time < nextStatsTime)
            {
                return;
            }
            nextStatsTime = Time.time + refreshInterval;
            RefreshStats();
        }

        public void RefreshStats()
        {
            if (brain == null) return;

            CharacterBehavior current = brain.CurrentBehavior;
            behaviorNow = current != null ? current.DisplayName : "none";
            commandNow = brain.ActiveCommandBehavior != null ? brain.ActiveCommandBehavior.DisplayName : "none";
            ragdolledNow = brain.IsRagdolled;
            affinityNow = $"{brain.Affinity.Value:F1} ({brain.Affinity.Tier})" + (brain.Affinity.IsRebellious ? "Rebellious" : "");
            CharacterMood mood = brain.Mood;
            moodNow = mood != null ? $"{mood.Value:F2} ({mood.CurrentStatus})" : "none";
            needsNow = $"Hunger: {brain.Needs.GetValue(NeedType.Hunger):F0} | Energy: {brain.Needs.GetValue(NeedType.Energy):F0} " + 
                       $"Social: {brain.Needs.GetValue(NeedType.Social):F0} | Comfort: {brain.Needs.GetValue(NeedType.Comfort):F0}";
        }

        private void RefreshStatsNow()
        {
            RefreshStats();
        }

        // Commands (Wheel)
        [Button("Follow Me", EButtonEnableMode.Playmode)]
        private void FollowMe() => SendCommand(InteractionType.Follow);

        [Button("Stop", EButtonEnableMode.Playmode)]
        private void Stop() => SendCommand(InteractionType.Stop);

        [Button("Call To Player", EButtonEnableMode.Playmode)]
        private void CallToPlayer() => SendCommand(InteractionType.CallToPlayer);

        [Button("Go To Test Point", EButtonEnableMode.Playmode)]
        private void GoTRoTestPoint()
        {
            if(testPoint == null)
            {
                Report("Assign Test Point first!");
                return;
            }
            Transform who = Player;
            if (who == null)
            {
                Report("No player!");
                return;
            }

            InteractionContext ctx = InteractionContext.GoTo(InteractionSource.DesktopWheel, who, testPoint.position);
            Report($"GoToLocation -> {brain.Interact(in ctx)}");
        }

        [Button("Hug", EButtonEnableMode.Playmode)]
        private void Hug() => SendCommand(InteractionType.Hug);

        // Physical
        [Button("Poke Head", EButtonEnableMode.Playmode)]
        private void PokeHead()
        {
            Transform who = Player;
            if (who == null)
            {
                Report("No player!");
                return;
            }

            Vector3 point = brain.transform.position + Vector3.up * 1.6f;
            InteractionContext ctx = InteractionContext.Physical(
                InteractionType.Poke, InteractionPhase.Instant, InteractionSource.DesktopMouse, who, 
                HumanBodyBones.Head, point, Vector3.zero);
            Report($"Poke -> {brain.Interact(in ctx)}");
        }

        [Button("Headpat", EButtonEnableMode.Playmode)]
        private void Headpat()
        {
            Transform who = Player;
            if (who == null)
            {
                Report("No player!");
                return;
            }

            Vector3 point = brain.transform.position + Vector3.up * 1.6f;
            InteractionContext begin = InteractionContext.Physical(
                InteractionType.HeadPat, InteractionPhase.Begin, InteractionSource.DesktopMouse, who,
                HumanBodyBones.Head, point, Vector3.zero);
            Report($"Headpat Begin -> {brain.Interact(in begin)}");

            Invoke(nameof(EndHeadpat), 1f);
        }

        private void EndHeadpat()
        {
            Transform who = Player;
            if (who == null) return;

            Vector3 point = brain.transform.position + Vector3.up * 1.6f;
            InteractionContext end = InteractionContext.Physical(
                InteractionType.HeadPat, InteractionPhase.End, InteractionSource.DesktopMouse, who,
                HumanBodyBones.Head, point, Vector3.zero);
            Report($"Headpat End -> {brain.Interact(in end)}");
        }

        // Physics

        [Button("Knock Down", EButtonEnableMode.Playmode)]
        private void KnockDown()
        {
            brain.Knockdown();
            Report("Knocked down!");
        }

        [Button("Wake Up", EButtonEnableMode.Playmode)]
        private void WakeUp()
        {
            brain.WakeUp();
            Report("Woke up!");
        }

        private void ForceRagdollChanged()
        {
            if (brain == null) return;

            brain.SetForcedRagdoll(forceRagdoll);
            Report(forceRagdoll ? "Forced Ragdoll ON" : "Forced Ragdoll OFF");
        }

        // Needs
        [Button("All Needs 100", EButtonEnableMode.Playmode)]
        private void AllNeedsFull()
        {
            SetNeed(NeedType.Hunger, 100f);
            SetNeed(NeedType.Energy, 100f);
            SetNeed(NeedType.Social, 100f);
            SetNeed(NeedType.Comfort, 100f);
            Report("All needs 100!");
        }

        [Button("Make Hungry (Hunger 10)", EButtonEnableMode.Playmode)]
        private void MakeHungry()
        {
            SetNeed(NeedType.Hunger, 10f);
            Report("Set Hunger to 10!");
        }

        [Button("Make Tired (Energy 10)", EButtonEnableMode.Playmode)]
        private void MakeTired()
        {
            SetNeed(NeedType.Energy, 10f);
            Report("Set Energy to 10!");
        }

        [Button("Make Lonely (Social 10)", EButtonEnableMode.Playmode)]
        private void MakeLonely()
        {
            SetNeed(NeedType.Social, 10f);
            Report("Set Social to 10!");
        }

        // Affinity
        [Button("Affinity Hostile (-50)", EButtonEnableMode.Playmode)]
        private void AffinityHostile() => SetAffinity(-50f);

        [Button("Affinity Neutral (0)", EButtonEnableMode.Playmode)]
        private void AffinityNeutral() => SetAffinity(0f);

        [Button("Affinity Friendly (+25)", EButtonEnableMode.Playmode)]
        private void AffinityFriendly() => SetAffinity(25f);

        [Button("Affinity Trusted (+55)", EButtonEnableMode.Playmode)]
        private void AffinityTrusted() => SetAffinity(55f);

        [Button("Affinity Companion (+85)", EButtonEnableMode.Playmode)]
        private void AffinityCompanion() => SetAffinity(85f);

        // Status
        [Button("Log Status", EButtonEnableMode.Playmode)]
        private void LogStatus()
        {
            RefreshStats();

            string text =
                $"[{name}] behavior={behaviorNow}, command={commandNow}, ragdolled={ragdolledNow} " +
                $"affinity={affinityNow} mood={moodNow} | {needsNow}";

            Report(text);
            Debug.Log(text, this);
        }
        #region Helpers
        private void SendCommand(InteractionType type)
        {
            Transform who = Player;
            if (who == null)
            {
                Report("No player!");
                return;
            }

            InteractionContext ctx = InteractionContext.Command(type, InteractionSource.DesktopWheel, who);
            Report($"{type} -> {brain.Interact(in ctx)}");
        }

        private void SetNeed(NeedType need, float value)
        {
            brain.Needs.SetValue(need, value);
        }

        private void SetAffinity(float value)
        {
            brain.Affinity.SetAffinity(value);
            Report($"Affiniy {value:0} -> tier {brain.Affinity.Tier}");
        }

        private void Report(string text)
        {
            lastResult = text;
            Debug.Log($"[Character Test Tools] {text}", this);
        }
        #endregion
    }
}
#endif