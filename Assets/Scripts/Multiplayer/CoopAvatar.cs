using Fusion;
using TMPro;
using UnityEngine;

/// <summary>
/// A player's visible nurse in co-op (the Nurse_Player model, tinted per player, with a "Player N" tag that
/// also shows the held item). Its owner moves it to follow their first-person nurse every frame; Fusion's
/// NetworkTransform shows it to the other player. The owner's own copy is hidden and has no collider.
///
/// Item handoff: looking at the other player's avatar while holding an item and pressing E (the regular
/// interact key) offers it. The giver's item leaves their hands into a pending slot; the receiver's game
/// accepts only if their hands are empty, then answers; the giver drops the pending item on "accepted" or
/// takes it back on "refused". The item is never in two pairs of hands, and never lost.
/// </summary>
public class CoopAvatar : NetworkBehaviour
{
    public static readonly Color Player1Color = new(0.36f, 0.71f, 0.92f); // blueprint marker 1 (blue)
    public static readonly Color Player2Color = new(0.45f, 0.82f, 0.62f); // blueprint marker 2 (green)

    [SerializeField] private Renderer[] tintedRenderers;
    [Tooltip("Material (name prefix) on the nurse model that takes the player colour: the uniform.")]
    [SerializeField] private string uniformMaterial = "Nurse_Teal";
    [SerializeField] private TextMeshPro nameTag;
    [SerializeField] private NurseInteractable interactable;
    [SerializeField] private Collider bodyCollider;

    [Networked] public int PlayerNumber { get; set; }
    [Networked] private NetworkString<_32> HeldItemName { get; set; }

    private Transform followed;
    private NurseItemCarrier localCarrier;
    private ItemData pendingGift;
    private string toast;
    private float toastUntil;
    private int tintedFor;

    public static Color ColorOf(int playerNumber) => playerNumber == 1 ? Player1Color : Player2Color;
    public bool IsBusyGiving => pendingGift != null;

    public override void Spawned()
    {
        localCarrier = CoopItems.LocalCarrier();

        if (Object.HasStateAuthority)
        {
            NurseFPSController nurse = FindAnyObjectByType<NurseFPSController>();
            followed = nurse != null ? nurse.transform : null;
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
                r.enabled = false; // you don't see your own body from first person
            if (bodyCollider != null) bodyCollider.enabled = false;
            if (interactable != null) interactable.enabled = false;
        }
        else if (interactable != null)
        {
            interactable.onInteractBy.AddListener(OnLocalNurseInteract);
        }
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        if (interactable != null)
            interactable.onInteractBy.RemoveListener(OnLocalNurseInteract);
    }

    private void LateUpdate()
    {
        if (Object == null || !Object.IsValid)
            return;

        if (Object.HasStateAuthority)
        {
            if (followed != null)
                transform.SetPositionAndRotation(followed.position, Quaternion.Euler(0f, followed.eulerAngles.y, 0f));
            string held = localCarrier != null && localCarrier.HeldItem != null ? localCarrier.HeldItem.itemName : "";
            if (HeldItemName.ToString() != held)
                HeldItemName = held;
            return;
        }

        if (tintedFor != PlayerNumber)
            Tint();

        string item = HeldItemName.ToString();
        if (nameTag != null)
        {
            nameTag.text = string.IsNullOrEmpty(item) ? $"Player {PlayerNumber}" : $"Player {PlayerNumber}\n<size=70%>{item}</size>";
            Camera cam = Camera.main;
            if (cam != null)
                nameTag.transform.rotation = Quaternion.LookRotation(nameTag.transform.position - cam.transform.position);
        }

        if (interactable != null)
        {
            ItemData mine = localCarrier != null ? localCarrier.HeldItem : null;
            interactable.prompt = mine == null ? $"Player {PlayerNumber}"
                : !string.IsNullOrEmpty(item) ? $"Player {PlayerNumber}'s hands are full"
                : $"Give {mine.itemName} to Player {PlayerNumber}";
        }
    }

    private void Tint()
    {
        tintedFor = PlayerNumber;
        Color c = ColorOf(PlayerNumber);
        if (tintedRenderers != null)
            foreach (Renderer r in tintedRenderers)
                if (r != null)
                    foreach (Material m in r.materials) // instances: each avatar its own colour
                        if (m.name.StartsWith(uniformMaterial))
                            m.color = c;
        if (nameTag != null)
            nameTag.color = c;
    }

    // ---------------------------------------------------------------- handoff

    /// <summary>The local nurse pressed E on this (remote) avatar.</summary>
    private void OnLocalNurseInteract(GameObject _)
    {
        if (localCarrier == null || !localCarrier.IsHolding)
            return;
        if (!Runner.TryGetPlayerObject(Runner.LocalPlayer, out NetworkObject mineObj) ||
            !mineObj.TryGetComponent(out CoopAvatar mine) || mine.IsBusyGiving)
            return;
        if (!string.IsNullOrEmpty(HeldItemName.ToString()))
        {
            mine.ShowToast($"Player {PlayerNumber}'s hands are full.");
            return;
        }

        ItemData item = localCarrier.TakeHeldItem();
        mine.pendingGift = item;
        mine.ShowToast($"Handing {item.itemName} to Player {PlayerNumber}...");
        RPC_Offer(CoopItems.Id(item), Runner.LocalPlayer);
    }

    /// <summary>Runs on the receiver's game (this avatar's owner).</summary>
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_Offer(string itemId, PlayerRef giver)
    {
        ItemData item = CoopItems.Find(itemId);
        bool accepted = item != null && localCarrier != null && !localCarrier.IsHolding && localCarrier.TryHold(item);
        if (accepted)
            ShowToast($"Player {(PlayerNumber == 1 ? 2 : 1)} gave you {item.itemName}.");

        if (Runner.TryGetPlayerObject(giver, out NetworkObject giverObj) && giverObj.TryGetComponent(out CoopAvatar giverAvatar))
            giverAvatar.RPC_OfferAnswer(accepted);
    }

    /// <summary>Runs on the giver's game (this avatar's owner).</summary>
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_OfferAnswer(NetworkBool accepted)
    {
        if (pendingGift == null)
            return;

        string other = $"Player {(PlayerNumber == 1 ? 2 : 1)}";
        if (accepted)
            ShowToast($"Gave {pendingGift.itemName} to {other}.");
        else
        {
            ShowToast($"{other} couldn't take it.");
            if (localCarrier != null && !localCarrier.IsHolding)
                localCarrier.TryHold(pendingGift);
        }
        pendingGift = null;
    }

    private void ShowToast(string message)
    {
        toast = message;
        toastUntil = Time.unscaledTime + 2.5f;
    }

    private void OnGUI()
    {
        if (toast == null || Time.unscaledTime > toastUntil || Object == null || !Object.IsValid || !Object.HasStateAuthority)
            return;
        var style = new GUIStyle(GUI.skin.box) { fontSize = 20, alignment = TextAnchor.MiddleCenter };
        style.normal.textColor = Color.white;
        GUI.Box(new Rect(Screen.width / 2f - 260, Screen.height * 0.7f, 520, 44), toast, style);
    }
}
