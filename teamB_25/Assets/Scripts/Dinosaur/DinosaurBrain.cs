using UnityEngine;

/// <summary>恐竜の状態</summary>
public enum DinosaurState
{
    Patrol,    // 巡回：決まったルートを歩く
    Idle,      // 待機：立ち止まって見回す
    Vigilance, // 警戒：音がした場所を調べる
    Chase,     // 追跡：プレイヤーを追いかける
    Roar,      // 咆哮：見つけたことをプレイヤーに知らせる
}

/// <summary>
/// 恐竜の「判断」。知覚の結果を受け取り、次の状態を決める。
/// 状態遷移はすべてこのクラスの Evaluate() にある。移動や音は扱わない。
/// </summary>
public class DinosaurBrain
{
    private const float IdleDuration = 4f;     // 待機する秒数
    private const float RoarDuration = 2.5f;   // 咆哮する秒数（プレイヤーが逃げ始める猶予になる）
    private const float SearchDuration = 3f;   // 音がした場所で見回す秒数
    private const float ArriveDistance = 1.5f; // 音がした場所に着いたとみなす距離

    private readonly float lostSightDelay; // 見失ってから追跡をやめるまでの秒数

    private DinosaurState current = DinosaurState.Patrol;
    private float stateTimer = 0f; // 今の状態になってからの秒数
    private float lostSightTimer = 0f; // 見失ってからの秒数
    private float searchTimer = 0f;    // 音がした場所で見回している秒数
    private float nextIdleTime = 0f;   // 次に待機へ入る時刻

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

    // 次の状態を決める。今の状態を続けるときは current を返す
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
                        // いきなり追跡せず、必ず咆哮をはさむ（BGMと警告UIは咆哮で出る）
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
                // 一瞬見失っただけで諦めないよう、しばらく追い続ける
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
