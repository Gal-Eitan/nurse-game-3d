using System.Collections;
using Fusion;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The shared side of a co-op shift, on a scene NetworkObject in MediumCoop. Its state authority (Player 1)
/// writes the shift clock and the Shift Penalty; the other player's HUD follows them. Hunger and wakefulness
/// stay with each player (their own PlayerStats and vending machines). The shift ends the same way for both:
/// Player 1's clock running out is a win; either player's game over (Shift Penalty full, or their own hunger or
/// wakefulness empty) is a loss for both, decided by Player 1 and sent to everyone. It also puts each local
/// nurse on their spawn (blueprint markers 1 and 2) and spawns their visible avatar.
/// </summary>
public class CoopShift : NetworkBehaviour
{
    [SerializeField] private NetworkObject avatarPrefab;
    [SerializeField] private string firstSpawnName = "PlayerSpawn";
    [SerializeField] private string secondSpawnName = "PlayerSpawn2";

    [Networked] private float DistanceFromDismissal { get; set; }
    [Networked] private float SecondsLeft { get; set; }
    [Networked] private NetworkBool Ready { get; set; }

    private PlayerStats stats;
    private ShiftTimer timer;
    private ShiftOutcomeController outcome;

    public override void Spawned()
    {
        stats = FindAnyObjectByType<PlayerStats>();
        timer = FindAnyObjectByType<ShiftTimer>();
        outcome = FindAnyObjectByType<ShiftOutcomeController>();
        if (outcome != null)
            outcome.EndOverride = OnLocalEnd;

        int number = Runner.IsSharedModeMasterClient ? 1 : 2;
        Transform spawn = FindSpawn(number);
        StartCoroutine(PlaceLocalNurse(spawn));
        SpawnAvatar(number, spawn);

        if (Object.HasStateAuthority)
        {
            WriteState();
            Ready = true;
        }
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        if (outcome != null && outcome.EndOverride == (System.Action<ShiftOutcome, ShiftEndReason>)OnLocalEnd)
            outcome.EndOverride = null;
    }

    // ---------------------------------------------------------------- players

    private Transform FindSpawn(int number)
    {
        GameObject spawn = GameObject.Find(number == 1 ? firstSpawnName : secondSpawnName);
        return spawn != null ? spawn.transform : null;
    }

    private IEnumerator PlaceLocalNurse(Transform spawn)
    {
        // Twice: now and after the first frame, in case the nurse's own Start snaps it to PlayerSpawn afterwards.
        for (int i = 0; i < 2; i++)
        {
            Place(spawn);
            yield return null;
        }
    }

    private static void Place(Transform spawn)
    {
        NurseFPSController nurse = FindAnyObjectByType<NurseFPSController>();
        if (nurse == null || spawn == null)
            return;

        var cc = nurse.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        nurse.transform.SetPositionAndRotation(spawn.position, Quaternion.Euler(0f, spawn.eulerAngles.y, 0f));
        if (cc != null) cc.enabled = true;

        var agent = nurse.GetComponent<NavMeshAgent>();
        if (agent != null && agent.isOnNavMesh)
            agent.Warp(spawn.position);
    }

    private void SpawnAvatar(int number, Transform spawn)
    {
        if (avatarPrefab == null)
        {
            Debug.LogError("CoopShift: no avatar prefab assigned.");
            return;
        }

        Vector3 position = spawn != null ? spawn.position : Vector3.zero;
        NetworkObject avatar = Runner.Spawn(avatarPrefab, position, Quaternion.identity, Runner.LocalPlayer,
            (runner, obj) => obj.GetComponent<CoopAvatar>().PlayerNumber = number);
        Runner.SetPlayerObject(Runner.LocalPlayer, avatar);
    }

    // ---------------------------------------------------------------- shared clock and Shift Penalty

    private void WriteState()
    {
        if (stats != null) DistanceFromDismissal = stats.GetValue(PlayerStats.Stat.DistanceFromDismissal);
        if (timer != null) SecondsLeft = timer.RemainingSeconds;
    }

    public override void FixedUpdateNetwork()
    {
        if (Object.HasStateAuthority)
            WriteState();
    }

    public override void Render()
    {
        if (Object.HasStateAuthority || !Ready)
            return;

        if (stats != null && Mathf.Abs(stats.GetValue(PlayerStats.Stat.DistanceFromDismissal) - DistanceFromDismissal) > 0.01f)
            stats.SyncDistanceFromDismissal(DistanceFromDismissal);
        if (timer != null && Mathf.Abs(timer.RemainingSeconds - SecondsLeft) > 0.5f)
            timer.SyncRemainingSeconds(SecondsLeft);
    }

    // ---------------------------------------------------------------- shared outcome

    private void OnLocalEnd(ShiftOutcome result, ShiftEndReason reason)
    {
        if (Object.HasStateAuthority)
            RPC_End((int)result, (int)reason, 1); // Player 1's own game over
        else if (reason != ShiftEndReason.ShiftTimeUp) // Player 1's clock decides the win
            RPC_ReportEnd((int)result, (int)reason);
    }

    /// <summary>Player 2's game over (their hunger or wakefulness, or the synced Shift Penalty).</summary>
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_ReportEnd(int result, int reason) => RPC_End(result, reason, 2);

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_End(int result, int reason, int playerNumber)
    {
        if (CoopSession.Current != null)
            CoopSession.Current.MarkShiftEnded();
        if (outcome == null)
            return;

        // Hunger and wakefulness are personal, so say whose ran out; the Shift Penalty is shared.
        var endReason = (ShiftEndReason)reason;
        bool personal = endReason == ShiftEndReason.TooHungry || endReason == ShiftEndReason.FellAsleep;
        int local = Runner.IsSharedModeMasterClient ? 1 : 2;
        outcome.FailedBy = !personal ? null
            : playerNumber == local ? $"You (Player {playerNumber})" : $"Player {playerNumber}";
        outcome.End((ShiftOutcome)result, endReason);
    }
}
