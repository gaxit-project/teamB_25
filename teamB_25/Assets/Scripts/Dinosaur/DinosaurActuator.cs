using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// 恐竜の「行動」。渡された状態に合わせて、移動・アニメーション・音を実行する。
/// 状態は決めない（決めるのは DinosaurBrain）。
/// </summary>
public class DinosaurActuator
{
    private readonly Transform self;
    private readonly Transform model; // 見た目を進行方向へ向けるために使用
    private readonly NavMeshAgent agent;
    private readonly DinosaurAnimationManager animationManager;
    private readonly WarningUIManager warningUIManager;

    private readonly Transform[] patrolPoints;
    private readonly float patrolSpeed;
    private readonly float vigilanceSpeed;
    private readonly float chaseSpeed;
    private readonly float turnSpeed;

    private DinosaurState currentState = DinosaurState.Patrol;
    private int patrolDest = 0;
    private bool playedIdleAnimation = false;
    private bool hasRoared = false;
    private string currentSE = ""; // 現在再生中の足音SE名

    // 実際に動いているか。止まっている間は向きの更新と足音を止める
    private bool IsMoving => agent.velocity.sqrMagnitude > 0.01f;

    public DinosaurActuator(Transform self, Transform model, NavMeshAgent agent,
        DinosaurAnimationManager animationManager, WarningUIManager warningUIManager,
        Transform[] patrolPoints, float patrolSpeed, float vigilanceSpeed,
        float chaseSpeed, float turnSpeed)
    {
        this.self = self;
        this.model = model;
        this.agent = agent;
        this.animationManager = animationManager;
        this.warningUIManager = warningUIManager;
        this.patrolPoints = patrolPoints;
        this.patrolSpeed = patrolSpeed;
        this.vigilanceSpeed = vigilanceSpeed;
        this.chaseSpeed = chaseSpeed;
        this.turnSpeed = turnSpeed;

        // 恐竜らしい曲がり方にするため、回転はNavMeshAgentに任せない
        agent.updateRotation = false;

        if (patrolPoints.Length > 0 && patrolPoints[patrolDest] != null)
        {
            agent.SetDestination(patrolPoints[patrolDest].position);
        }
    }

    // 進んでいる方向へ少しずつ向きを変える
    public void TurnToMoveDirection()
    {
        if (!IsMoving) return;

        Quaternion targetRotation = Quaternion.LookRotation(agent.velocity.normalized);

        // モデルの正面が -Z のため、180度補正をかけている
        model.rotation = Quaternion.Slerp(
            model.rotation,
            targetRotation * Quaternion.Euler(0f, 180f, 0f),
            turnSpeed * Time.deltaTime
        );
    }

    // FixedUpdate ごとに1回呼び、状態に合わせて動く
    public void Act(DinosaurState state, Vector3 playerPosition, Vector3 soundPosition)
    {
        if (state != currentState)
        {
            SwitchState(state);
        }

        switch (currentState)
        {
            case DinosaurState.Patrol: Patrol(); break;
            case DinosaurState.Idle: Idle(); break;
            case DinosaurState.Vigilance: Vigilance(soundPosition); break;
            case DinosaurState.Roar: Roar(); break;
            case DinosaurState.Chase: Chase(playerPosition); break;
        }

        UpdateFootstepSE();
    }

    // 状態が変わったときに1回だけ行う処理
    private void SwitchState(DinosaurState newState)
    {
        // 追跡をやめるときは追跡BGMと警告UIを止める
        if (currentState == DinosaurState.Chase)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.StopBGM();
            if (warningUIManager != null) warningUIManager.HideWarning();
        }

        currentState = newState;

        switch (newState)
        {
            case DinosaurState.Patrol:
                agent.speed = patrolSpeed;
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
                agent.speed = vigilanceSpeed;
                agent.isStopped = false;
                break;

            case DinosaurState.Roar:
                hasRoared = false;
                agent.isStopped = true;
                if (AudioManager.Instance != null) AudioManager.Instance.PlayBGM("ChaseBGM");
                if (warningUIManager != null) warningUIManager.ShowWarning();
                break;

            case DinosaurState.Chase:
                agent.speed = chaseSpeed;
                agent.stoppingDistance = 0f; // 手前で止まらず、触れるところまで近づく
                agent.isStopped = false;
                break;
        }
    }

    // 巡回ポイントを順番に回る
    private void Patrol()
    {
        if (patrolPoints.Length == 0) return;

        animationManager?.PlayWalk();

        if (!agent.pathPending && agent.remainingDistance <= 0.2f)
        {
            patrolDest = (patrolDest + 1) % patrolPoints.Length;
            agent.SetDestination(patrolPoints[patrolDest].position);
        }
    }

    // 立ち止まって見回す
    private void Idle()
    {
        LookAround();

        if (playedIdleAnimation) return;

        // 生き物らしく見せるため、20%の確率で匂いを嗅ぐ
        if (Random.value < 0.8f) animationManager?.PlayIdle();
        else animationManager?.PlaySniff();

        playedIdleAnimation = true;
    }

    // 音がした場所へゆっくり近づき、着いたら見回す
    private void Vigilance(Vector3 soundPosition)
    {
        agent.SetDestination(soundPosition);

        if (IsMoving)
        {
            animationManager?.PlayWalk();
        }
        else
        {
            animationManager?.PlayIdle();
            LookAround();
        }
    }

    // その場で止まり、1回だけ吠える
    private void Roar()
    {
        agent.velocity = Vector3.zero;
        agent.isStopped = true;

        if (hasRoared) return;

        animationManager?.PlayRoar();
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySE("Rouring", self.position);
        hasRoared = true;
    }

    // プレイヤーを走って追いかける
    private void Chase(Vector3 playerPosition)
    {
        agent.isStopped = false;
        animationManager?.PlayRun();
        agent.SetDestination(playerPosition);
    }

    // 首振り演出
    private void LookAround()
    {
        float rotationSpeed = 30f;
        self.Rotate(0f, Mathf.Sin(Time.time * 2f) * rotationSpeed * Time.deltaTime, 0f);
    }

    // 足音を、今の動きに合わせて切り替える。
    // 状態ごとに鳴らすと止め忘れが起きるため、毎回ここで決める
    private void UpdateFootstepSE()
    {
        if (AudioManager.Instance == null) return;

        string newSE = GetFootstepSE();
        if (currentSE == newSE) return;

        if (currentSE != "") AudioManager.Instance.DestroySE(currentSE, self);
        if (newSE != "") AudioManager.Instance.PlaySELoop(newSE, self);
        currentSE = newSE;
    }

    // 今鳴らす足音。止まっているときは空文字
    private string GetFootstepSE()
    {
        if (!IsMoving) return "";
        return currentState == DinosaurState.Chase ? AudioDefine.Dash : AudioDefine.Walk;
    }
}
