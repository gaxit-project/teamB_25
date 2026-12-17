using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class Dinosaur_Base : MonoBehaviour
{
    // === 必須コンポーネント ===
    private NavMeshAgent agent;
    private DinosaurAnimationManager animationManager;

    // === 参照 ===
    private Transform playerTransform;
    private PlayerBase playerScript;
    private DinosaurSensor sensor;
    private DinosaurBrain brain;
    [SerializeField] private Transform modelTransform; // 見た目を進行方向へ向けるために使用
    [SerializeField] private WarningUIManager warningUIManager; // 視野狭窄UI

    // === Patrol(巡回) ===
    [Header("Patrol 設定")]
    [SerializeField] private Transform[] patrolPoints;
    [SerializeField] private float patrolSpeed = 2f;
    private int patrolDest = 0;

    // === Idle ===
    private bool playedIdleAnimation = false;

    // === Vigilance(警戒) ===
    [Header("Vigilance 設定")]
    [SerializeField] private float vigilanceWalkDistance = 20f;
    [SerializeField] private float vigilanceRunDistance = 30f;
    [SerializeField] private float vigilanceSpeed = 2f;

    // === Chase(追跡) ===
    [Header("Chase 設定")]
    [SerializeField] private float chaseSpeed = 6f;
    [SerializeField] private float lostSightDelay = 2.0f;

    // === Roar(咆哮) ===
    private bool hasRoared = false;

    // === 回転・視野 ===
    [SerializeField] private float turnSpeed = 2f;

    [Header("視野角設定")]
    [SerializeField] private float detectionRange = 10f;
    [SerializeField] private float detectionAngle = 30f;

    // === ロッカーに入ったところを見られているかどうか ===
    private bool isLooked = false;
    public bool IsLooked => isLooked;

    // === 見ている恐竜の一元化 ===
    public static List<Dinosaur_Base> dinosLookingAtPlayer = new List<Dinosaur_Base>();

    private string currentSE = ""; // 現在再生中の足音SE名

    // === 現在の状態 ===
    private DinosaurState currentState = DinosaurState.Patrol;

    private void Awake()
    {
        animationManager = GetComponent<DinosaurAnimationManager>();
    }

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();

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

        sensor = new DinosaurSensor(transform, playerTransform, playerScript,detectionRange, detectionAngle,vigilanceWalkDistance, vigilanceRunDistance);
        brain = new DinosaurBrain(vigilanceRunDistance, lostSightDelay);
        // 恐竜らしい曲がり方にするため、回転はNavMeshAgentに任せず FixedUpdate で制御する
        agent.updateRotation = false;

        if (patrolPoints.Length > 0 && patrolPoints[patrolDest] != null)
        {
            agent.SetDestination(patrolPoints[patrolDest].position);
        }
    }

    // 処理順: 向き更新 → 視界判定 → 状態遷移 → 各状態の挙動
    void FixedUpdate()
    {
        if (agent.velocity.sqrMagnitude > 0.01f)
        {
            Vector3 direction = agent.velocity.normalized;
            Quaternion targetRotation = Quaternion.LookRotation(direction);

            // モデルの正面が -Z のため、180度補正をかけている
            modelTransform.rotation = Quaternion.Slerp(
                modelTransform.rotation,
                targetRotation * Quaternion.Euler(0f, 180f, 0f),
                turnSpeed * Time.deltaTime
            );
        }

        DinosaurState next = brain.Think(sensor.CanSeePlayer(), sensor.HearFootstep(), sensor.DistanceToPlayer);
        if (next != currentState)
        {
            SwitchState(next);
        }

        switch (currentState)
        {
            case DinosaurState.Patrol: PatrolState(); break;
            case DinosaurState.Idle: IdleState(); break;
            case DinosaurState.Vigilance: VigilanceState(); break;
            case DinosaurState.Roar: RoarState(); break;
            case DinosaurState.Chase: ChaseState(); break;
        }
        
    }

    void SwitchState(DinosaurState newState)
    {
        // Chaseを抜けるときは追跡BGMと警告UIを止める
        if (currentState == DinosaurState.Chase && newState != DinosaurState.Chase)
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.StopBGM();
            }
            if (warningUIManager != null)
            {
                warningUIManager.HideWarning();
            }
        }

        // 現在の状態のリセット
        switch (currentState)
        {
            case DinosaurState.Idle:
                playedIdleAnimation = false;
                break;

            case DinosaurState.Roar:
                hasRoared = false;
                break;
        }

        currentState = newState;

        // 新しい状態の初期処理
        switch (newState)
        {
            case DinosaurState.Patrol:
                SetSpeedForState(DinosaurState.Patrol);
                if (patrolPoints.Length > 0)
                {
                    agent.isStopped = false;
                    agent.SetDestination(patrolPoints[patrolDest].position);
                }
                break;

            case DinosaurState.Idle:
                playedIdleAnimation = false;
                agent.isStopped = true;
                break;

            case DinosaurState.Vigilance:
                SetSpeedForState(DinosaurState.Vigilance);
                agent.isStopped = false;
                break;

            case DinosaurState.Roar:
                hasRoared = false;
                agent.isStopped = true;
                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.PlayBGM("ChaseBGM");
                }
                if (warningUIManager != null)
                {
                    warningUIManager.ShowWarning();
                }
                break;

            case DinosaurState.Chase:
                SetSpeedForState(DinosaurState.Chase);
                agent.isStopped = false;
                break;
        }
    }

    // 足音SEの切り替え。同じSEが鳴っている間は再生し直さない
    private void UpdateFootstepSE(string newSE)
    {
        if (AudioManager.Instance == null) return;

        // IdleやRoar中は足音を鳴らさない
        if (currentState == DinosaurState.Idle || currentState == DinosaurState.Roar)
        {
            if (!string.IsNullOrEmpty(currentSE))
            {
                AudioManager.Instance.DestroySE(currentSE, transform);
                currentSE = "";
            }
            return;
        }

        if (currentSE != newSE)
        {
            if (!string.IsNullOrEmpty(currentSE))
            {
                AudioManager.Instance.DestroySE(currentSE, transform);
            }

            if (!string.IsNullOrEmpty(newSE))
            {
                AudioManager.Instance.PlaySELoop(newSE, transform);
            }

            currentSE = newSE;
        }
    }

    // 状態に応じた速度設定を一元化
    void SetSpeedForState(DinosaurState state)
    {
        switch (state)
        {
            case DinosaurState.Patrol:
                agent.speed = patrolSpeed;
                break;
            case DinosaurState.Vigilance:
                agent.speed = vigilanceSpeed;
                break;
            case DinosaurState.Chase:
                agent.speed = chaseSpeed;
                break;
        }
    }


    void PatrolState()
    {
        if (patrolPoints.Length == 0) return;

        UpdateFootstepSE(AudioDefine.Walk);
        animationManager?.PlayWalk();

        if (!agent.pathPending && agent.remainingDistance <= 0.2f)
        {
            patrolDest = (patrolDest + 1) % patrolPoints.Length;
            agent.SetDestination(patrolPoints[patrolDest].position);
        }
    }

    void IdleState()
    {
        // 首振り演出
        float rotationSpeed = 30f;
        transform.Rotate(0f, Mathf.Sin(Time.time * 2f) * rotationSpeed * Time.deltaTime, 0f);

        // Idleアニメは入場時に一度だけ再生（80%で通常、20%で匂いを嗅ぐ）
        if (!playedIdleAnimation)
        {
            if (Random.value < 0.8f && animationManager != null)
                animationManager.PlayIdle();
            else if (animationManager != null)
                animationManager.PlaySniff();

            playedIdleAnimation = true;
        }
    }

    // 警戒中はゆっくりプレイヤーへ近づく
    private void VigilanceState()
    {
        if (animationManager != null)
        {
            animationManager.PlayWalk();
        }

        if (playerTransform != null)
        {
            agent.SetDestination(playerTransform.position);
        }
    }

    void RoarState()
    {
        agent.velocity = Vector3.zero;
        agent.isStopped = true;

        if (!hasRoared)
        {
            animationManager?.PlayRoar();
            AudioManager.Instance?.PlaySE("Rouring", transform.position);
            hasRoared = true;
        }
    }

    void ChaseState()
    {
        agent.isStopped = false;
        animationManager?.PlayRun();
        agent.SetDestination(playerTransform.position);
        UpdateFootstepSE(AudioDefine.Dash);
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