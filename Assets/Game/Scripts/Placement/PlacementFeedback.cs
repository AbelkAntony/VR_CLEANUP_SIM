using System.Collections;
using UnityEngine;

namespace VRCleanupSim
{
    /// <summary>Provides configurable visual feedback for a placement zone.</summary>
    public sealed class PlacementFeedback : MonoBehaviour
    {
        [SerializeField] Renderer[] targetRenderers;
        [SerializeField] Color idleColor = new Color(0.12f, 0.35f, 0.7f);
        [SerializeField] Color successColor = new Color(0.12f, 0.8f, 0.25f);
        [SerializeField] Color errorColor = new Color(0.9f, 0.12f, 0.1f);
        [SerializeField, Min(0.1f)] float feedbackDuration = 1.25f;

        Coroutine resetRoutine;
        MaterialPropertyBlock propertyBlock;

        void Awake()
        {
            propertyBlock = new MaterialPropertyBlock();
            SetColor(idleColor);
        }

        public void ShowSuccess() => Show(successColor);
        public void ShowError() => Show(errorColor);

        void Show(Color color)
        {
            SetColor(color);
            if (resetRoutine != null)
                StopCoroutine(resetRoutine);
            resetRoutine = StartCoroutine(ResetAfterDelay());
        }

        IEnumerator ResetAfterDelay()
        {
            yield return new WaitForSeconds(feedbackDuration);
            SetColor(idleColor);
            resetRoutine = null;
        }

        void SetColor(Color color)
        {
            if (targetRenderers == null)
                return;

            foreach (Renderer target in targetRenderers)
            {
                if (target == null)
                    continue;
                target.GetPropertyBlock(propertyBlock);
                propertyBlock.SetColor("_BaseColor", color);
                propertyBlock.SetColor("_Color", color);
                target.SetPropertyBlock(propertyBlock);
            }
        }
    }
}
