using System.Collections.Generic;
using UnityEngine;

namespace Viva.CharacterFramework
{
    [DisallowMultipleComponent]
    public sealed class HeadpatAnimator : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private HeadpatController headpatController;
        [SerializeField] private Animator animator;

        [Header("Layer")]
        [SerializeField] private int headpatLayer = 1;
        [SerializeField] private float layerFadeSeconds = 0.4f;
        [SerializeField] private float clipCrossFadeSeconds = 0.35f;

        [Header("Parameters")]
        [SerializeField] private string correctHeadpatParam = "CorrectHeadpat";
        [SerializeField] private string roughnessParam = "HeadpatRoughness";

        [Header("States")]
        [SerializeField] private string startAngryState = "Headpat_Angry_Start";
        [SerializeField] private string startHappyState = "Headpat_Happy_Start";
        [SerializeField] private string startSatisfiedState = "Headpat_Satisfied_Start";

        [SerializeField] private bool logMissing = true;

        private readonly HashSet<string> warned = new HashSet<string>();
        private bool hasCorrectParam;
        private bool hasRoughParam;
        private float layerWeight;
        private bool layerActive;

        private void Awake()
        {
            if (headpatController == null)
            {
                headpatController = GetComponent<HeadpatController>();
            }
            if (animator == null)
            {
                animator = GetComponent<Animator>();
            }
            if (animator != null)
            {
                hasCorrectParam = HasParameter(correctHeadpatParam);
                hasRoughParam = HasParameter(roughnessParam);
                if (!hasCorrectParam)
                {
                    Report($"parameter: '{correctHeadpatParam}'");
                }
                if (!hasRoughParam)
                {
                    Report($"parameter: '{roughnessParam}'");
                }
            }
        }

        private void OnEnable()
        {
            if (headpatController == null) return;

            headpatController.BeganPat += OnBegan;
            headpatController.AcceptedPat += OnAccepted;
            headpatController.EndedPat += OnEnded;
        }

        private void OnDisable()
        {
            if (headpatController == null) return;

            headpatController.BeganPat -= OnBegan;
            headpatController.AcceptedPat -= OnAccepted;
            headpatController.EndedPat -= OnEnded;

        }

        private void Update()
        {
            if (animator == null) return;

            bool patting = headpatController != null && headpatController.IsPatting;
            if (patting)
            {
                layerActive = true;
                if (hasCorrectParam)
                {
                    animator.SetFloat(correctHeadpatParam, headpatController.Gentleness);
                }
                if (hasRoughParam)
                {
                    animator.SetFloat(roughnessParam, headpatController.Roughness01);
                }
            }

            float target = layerActive ? 1f : 0f;
            layerWeight = Mathf.MoveTowards(layerWeight, target, Time.deltaTime / layerFadeSeconds);
            if (headpatLayer < animator.layerCount)
            {
                animator.SetLayerWeight(headpatLayer, layerWeight);
            }
            if (!patting && layerWeight <= 0f)
            {
                layerActive = false;
            }
        }

        private void OnBegan()
        {
            layerActive = true;
            bool angry = headpatController.Mood != null && headpatController.Mood.CurrentStatus == CharacterMood.Status.Angry;
            Play(angry ? startAngryState : startHappyState);
        }

        private void OnAccepted()
        {
            bool happy = headpatController.Mood != null && headpatController.Mood.CurrentStatus == CharacterMood.Status.Happy;
            if (happy)
            {
                Play(startSatisfiedState);
            }
        }

        private void OnEnded(HeadpatController.ReleaseReason reason)
        {
            layerActive = false;
        }

        private void Play(string state)
        {
            if (animator == null || string.IsNullOrEmpty(state) || headpatLayer >= animator.layerCount)
            {
                return;
            }

            int hash = Animator.StringToHash(state);
            if (!animator.HasState(headpatLayer, hash))
            {
                Report($"state '{state}' on layer {headpatLayer}");
                return;
            }
            animator.CrossFade(state, clipCrossFadeSeconds, headpatLayer);
        }

        private bool HasParameter(string param)
        {
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.name == param)
                {
                    return true;
                }
            }

            return false;
        }

        private void Report(string warning)
        {
            if (!logMissing || !warned.Add(warning))
            {
                return;
            }

            Debug.LogWarning($"[Headpat Animator] {warning} not found in the Animator on '{name}'!", this);
        }
    }
}