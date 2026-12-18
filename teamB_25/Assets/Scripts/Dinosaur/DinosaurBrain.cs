using UnityEngine;

public enum DinosaurState
{
    Patrol,
    Idle,
    Vigilance,
    Chase,
    Roar,
}

/// <summary>
/// 恐竜の判断。知覚の結果から次の状態を決めるだけで、移動や音は扱わない。
/// </summary>
public class DinosaurBrain
{
    private const float IdleDuration = 4f;
    private const float RoarDuration = 2.5f;
    private const float SearchDuration = 3f;   // 音がした場所で見回す秒数
    private const float ArriveDistance = 1.5f; // 音がした場所に着いたとみなす距離

    private readonly float lostSightDelay; // 見失ってから追跡をやめるまでの秒数

    private DinosaurState current = DinosaurState.Patrol;
    private float stateTimer = 0f; // 今の状態になってからの秒数
    private float lostSightTimer = 0f;
    private float searchTimer = 0f;
    private float nextIdleTime = 0f;

    public DinosaurBrain(float lostSightDelay)
    {
        this.lostSightDelay = lostSightDelay;
    }

    // FixedUpdate ごとに1回呼び、今とるべき状態を返す
    public DinosaurState Think(bool isPlayerVisible, HeardFootstep footstep, float distanceToSound)
    {
        DinosaurState next = Evaluate(isPlayerVisible, footstep, distanceToSound);
        if (next != current)
        {
            current = next;
            stateTimer = 0f;
            lostSightTimer = 0f;
            searchTimer = 0f;
        }

        stateTimer += Time.deltaTime;
        return current;
    }

    private DinosaurState Evaluate(bool isPlayerVisible, HeardFootstep footstep, float distanceToSound)
    {
        switch (current)
        {
            case DinosaurState.Patrol:
                if (isPlayerVisible) return DinosaurState.Roar;
                if (RandomIdleTriggered()) return DinosaurState.Idle;
                switch (footstep)
                {
                    case HeardFootstep.RunNear:
                        return DinosaurState.Roar;
                    case HeardFootstep.Walk:
                    case HeardFootstep.RunFar:
                        return DinosaurState.Vigilance;
                }
                break;

            case DinosaurState.Idle:
                if (isPlayerVisible) return DinosaurState.Roar;
                if (stateTimer >= IdleDuration) return DinosaurState.Patrol;
                break;

            case DinosaurState.Vigilance:
                if (isPlayerVisible) return DinosaurState.Roar;
                // 音がした場所に着くまでと、また音がしたときは数え直す
                if (footstep != HeardFootstep.None || distanceToSound > ArriveDistance)
                {
                    searchTimer = 0f;
                    break;
                }
                searchTimer += Time.deltaTime;
                if (searchTimer >= SearchDuration) return DinosaurState.Patrol;
                break;

            case DinosaurState.Roar:
                if (stateTimer >= RoarDuration) return DinosaurState.Chase;
                break;

            case DinosaurState.Chase:
                // 一瞬見失っただけでは追跡をやめない
                if (isPlayerVisible)
                {
                    lostSightTimer = 0f;
                    break;
                }
                lostSightTimer += Time.deltaTime;
                if (lostSightTimer >= lostSightDelay) return DinosaurState.Patrol;
                break;
        }

        return current;
    }

    // 10～60秒おきに true を返す（true のたびに次回の時刻を決め直す）
    private bool RandomIdleTriggered()
    {
        if (Time.time < nextIdleTime) return false;

        nextIdleTime = Time.time + Random.Range(10f, 60f);
        return true;
    }
}