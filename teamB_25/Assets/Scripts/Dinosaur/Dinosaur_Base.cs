using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// 恐竜AIの入口。設定値を持ち、次の3つを順番に呼び出す。
///   知覚 DinosaurSensor   … 見えたか、聞こえたか
///   判断 DinosaurBrain    … 次にどの状態になるか
///   行動 DinosaurActuator … 移動・アニメーション・音
/// 連携: PlayerBase(プレイヤーの状態), DinosaurAnimationManager, AudioManager, WarningUIManager
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class Dinosaur_Base : MonoBehaviour
{
    // === 役割ごとのクラス ===
    private DinosaurSensor sensor;
    private DinosaurBrain brain;
    private DinosaurActuator actuator;

    // === 参照 ===
    private Transform playerTransform;
    private PlayerBase playerScript;
    [SerializeField] private Transform modelTransform; // 見た目を進行方向へ向けるために使用
    [SerializeField] private WarningUIManager warningUIManager; // 視野狭窄UI

    [Header("Patrol 設定")]
    [SerializeField] private Transform[] patrolPoints;
    [SerializeField] private float patrolSpeed = 2f;

    [Header("Vigilance 設定")]
    [SerializeField] private float vigilanceWalkDistance = 20f;
    [SerializeField] private float vigilanceRunDistance = 30f;
    [SerializeField] private float vigilanceSpeed = 2f;

    [Header("Chase 設定")]
    [SerializeField] private float chaseSpeed = 6f;
    [SerializeField] private float lostSightDelay = 2.0f;

    [SerializeField] private float turnSpeed = 2f;

    [Header("視野角設定")]
    [SerializeField] private float detectionRange = 10f;
    [SerializeField] private float detectionAngle = 30f;

    // 今プレイヤーが見えている恐竜の一覧。
    // 隠れるところを見られたかを、PlayerBase が恐竜全員分まとめて調べるために使う
    public static List<Dinosaur_Base> dinosLookingAtPlayer = new List<Dinosaur_Base>();

    void Start()
    {
        GameObject playerObj = GameObject.FindWithTag("Player");
        if (playerObj != null)
        {
            playerTransform = playerObj.transform;
        }
        playerScript = FindObjectOfType<PlayerBase>();

        if (playerTransform == null || playerScript == null || modelTransform == null)
        {
            enabled = false;
            return;
        }

        sensor = new DinosaurSensor(transform, playerTransform, playerScript,
            detectionRange, detectionAngle, vigilanceWalkDistance, vigilanceRunDistance);
        brain = new DinosaurBrain(lostSightDelay);
        actuator = new DinosaurActuator(transform, modelTransform,
            GetComponent<NavMeshAgent>(), GetComponent<DinosaurAnimationManager>(),
            warningUIManager, patrolPoints,
            patrolSpeed, vigilanceSpeed, chaseSpeed, turnSpeed);
    }

    // 向き更新 → 知覚 → 判断 → 行動 の順に処理する
    void FixedUpdate()
    {
        actuator.TurnToMoveDirection();

        bool canSeePlayer = sensor.CanSeePlayer();
        HeardFootstep footstep = sensor.HearFootstep();
        UpdateLookingList(canSeePlayer);

        DinosaurState state = brain.Think(
            canSeePlayer, footstep, sensor.DistanceToLastSound);

        actuator.Act(state, playerTransform.position, sensor.LastSoundPosition);
    }

    // プレイヤーが見えている間だけ、見ている恐竜の一覧に入れる
    private void UpdateLookingList(bool canSeePlayer)
    {
        if (!canSeePlayer)
        {
            dinosLookingAtPlayer.Remove(this);
        }
        else if (!dinosLookingAtPlayer.Contains(this))
        {
            dinosLookingAtPlayer.Add(this);
        }
    }

    // 一覧は static でシーンをまたいで残るため、いなくなるときに外す
    private void OnDisable()
    {
        dinosLookingAtPlayer.Remove(this);
    }

    public bool IsFoundingPlayer()
    {
        return playerScript != null && playerScript.IsFounding;
    }

    // 視野範囲をシーンビューに描画(エディタ専用)
    private void OnDrawGizmosSelected()
    {
        Vector3 origin = transform.position + Vector3.up * 1.5f;

        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(origin, detectionRange);

        Vector3 front = -transform.forward;
        Vector3 leftDir = Quaternion.Euler(0, -detectionAngle, 0) * front;
        Vector3 rightDir = Quaternion.Euler(0, detectionAngle, 0) * front;

        Gizmos.color = Color.yellow;
        Gizmos.DrawRay(origin, leftDir * detectionRange);
        Gizmos.DrawRay(origin, rightDir * detectionRange);

        Gizmos.color = Color.red;
        Gizmos.DrawRay(origin, front * detectionRange);
    }
}
