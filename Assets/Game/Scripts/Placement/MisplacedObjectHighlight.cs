using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VRCleanupSim
{
    /// <summary>URP-friendly ray-hover tint implemented with renderer property blocks.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(XRGrabInteractable))]
    public sealed class MisplacedObjectHighlight : MonoBehaviour
    {
        [SerializeField] CleanupItem item;
        [SerializeField] Renderer[] targetRenderers;
        [SerializeField] Color misplacedColor = new Color(1f, 0.035f, 0.025f, 1f);

        readonly HashSet<IXRHoverInteractor> rayHoverers = new HashSet<IXRHoverInteractor>();
        MaterialPropertyBlock[] originalBlocks;
        MaterialPropertyBlock highlightBlock;
        XRGrabInteractable grabInteractable;

        void Awake()
        {
            if (item == null) item = GetComponent<CleanupItem>();
            if (targetRenderers == null || targetRenderers.Length == 0) targetRenderers = GetComponentsInChildren<Renderer>(true);
            grabInteractable = GetComponent<XRGrabInteractable>();
            originalBlocks = new MaterialPropertyBlock[targetRenderers.Length];
            for (int i = 0; i < targetRenderers.Length; i++)
            {
                originalBlocks[i] = new MaterialPropertyBlock();
                targetRenderers[i].GetPropertyBlock(originalBlocks[i]);
            }
            highlightBlock = new MaterialPropertyBlock();
        }

        void OnEnable()
        {
            if (grabInteractable == null) grabInteractable = GetComponent<XRGrabInteractable>();
            grabInteractable.hoverEntered.AddListener(OnHoverEntered);
            grabInteractable.hoverExited.AddListener(OnHoverExited);
            if (item == null) item = GetComponent<CleanupItem>();
            if (item != null) item.PlacementCompleted += OnPlacementCompleted;
        }

        void OnDisable()
        {
            if (grabInteractable != null)
            {
                grabInteractable.hoverEntered.RemoveListener(OnHoverEntered);
                grabInteractable.hoverExited.RemoveListener(OnHoverExited);
            }
            if (item != null) item.PlacementCompleted -= OnPlacementCompleted;
            rayHoverers.Clear();
            SetHighlighted(false);
        }

        void OnHoverEntered(HoverEnterEventArgs args)
        {
            if (item == null || item.IsCorrectlyPlaced || !(args.interactorObject is XRRayInteractor ray)) return;
            if (rayHoverers.Add(ray)) SetHighlighted(true);
        }

        void OnHoverExited(HoverExitEventArgs args)
        {
            if (args.interactorObject is XRRayInteractor ray && rayHoverers.Remove(ray) && rayHoverers.Count == 0)
                SetHighlighted(false);
        }

        void OnPlacementCompleted(CleanupItem completedItem)
        {
            rayHoverers.Clear();
            SetHighlighted(false);
        }

        void SetHighlighted(bool highlighted)
        {
            if (targetRenderers == null || originalBlocks == null) return;
            for (int i = 0; i < targetRenderers.Length; i++)
            {
                Renderer target = targetRenderers[i];
                if (target == null) continue;
                if (!highlighted)
                {
                    target.SetPropertyBlock(originalBlocks[i]);
                    continue;
                }
                target.GetPropertyBlock(highlightBlock);
                highlightBlock.SetColor("_BaseColor", misplacedColor);
                highlightBlock.SetColor("_Color", misplacedColor);
                highlightBlock.SetColor("_EmissionColor", misplacedColor * 0.65f);
                target.SetPropertyBlock(highlightBlock);
            }
        }
    }
}
