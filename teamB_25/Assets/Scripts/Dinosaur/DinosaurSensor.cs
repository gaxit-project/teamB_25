using UnityEngine;

/// <summary>恐竜に聞こえたプレイヤーの足音</summary>
public enum HeardFootstep
{
    None,
    Walk,    // 近くで歩いた
    RunNear, // 近くで走った
    RunFar,  // 遠くで走った
}

/// <summary>
/// 恐竜の「知覚」。プレイヤーが見えるか、足音が聞こえるかを調べる。
/// 調べた結果を返すだけで、次の行動は決めない（決めるのは DinosaurBrain）。
/// </summary>
public class DinosaurSensor
{
    private const float EyeHeight = 1.5f; // 目線の高さ

    private readonly Transform self;
    private readonly Transform player;
    private readonly PlayerBase playerBase;
    private readonly float detectionRange;
    private readonly float detectionAngle;
    private readonly float walkHearingRange; // 歩く音が聞こえる距離
    private readonly float runHearingRange;  // 走る音が聞こえる距離
    private bool sawPlayer = false; // 隠れる直前まで見えていたかを覚えておく

    // 最後に足音が聞こえた場所
    public Vector3 LastSoundPosition { get; private set; }

    // 最後に足音が聞こえた場所までの水平距離
    public float DistanceToLastSound
    {
        get
        {
            Vector3 toSound = LastSoundPosition - self.position;
            toSound.y = 0f;
            return toSound.magnitude;
        }
    }

    public DinosaurSensor(Transform self, Transform player, PlayerBase playerBase,
        float detectionRange, float detectionAngle,
        float walkHearingRange, float runHearingRange)
    {
        this.self = self;
        this.player = player;
        this.playerBase = playerBase;
        this.detectionRange = detectionRange;
        this.detectionAngle = detectionAngle;
        this.walkHearingRange = walkHearingRange;
        this.runHearingRange = runHearingRange;
    }

    // プレイヤーが見えるか。
    // 隠れている間は調べ直さず、隠れる直前の結果を返す。
    // これで「隠れるところを見た恐竜だけがロッカーまで来る」動きになる
    public bool CanSeePlayer()
    {
        if (!playerBase.IsFounding)
        {
            sawPlayer = IsInSight();
        }
        return sawPlayer;
    }

    // どんな足音が聞こえたか。聞こえたら、その場所を覚える
    public HeardFootstep HearFootstep()
    {
        HeardFootstep footstep = CheckFootstep();
        if (footstep != HeardFootstep.None)
        {
            LastSoundPosition = player.position;
        }
        return footstep;
    }

    // 視野角 → 遮蔽物 の順で調べる
    private bool IsInSight()
    {
        Vector3 origin = self.position + Vector3.up * EyeHeight;
        Vector3 toPlayer = player.position - origin;
        toPlayer.y = 0f; // 高低差は無視し、水平方向だけで判定する
        Vector3 direction = toPlayer.normalized;

        // モデルの正面が -Z のため、forward の逆を正面として扱う
        if (Vector3.Angle(-self.forward, direction) > detectionAngle) return false;

        // ロッカーの周りには操作ガイド用のトリガーがある。
        // 無視しないと視線がトリガーに当たり、ロッカー前のプレイヤーが見えなくなる
        if (!Physics.Raycast(origin, direction, out RaycastHit hit, detectionRange,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;

        return hit.transform == player;
    }

    // 隠れ状態 → 距離 → 歩き・走り の順で調べる
    private HeardFootstep CheckFootstep()
    {
        if (playerBase.IsFounding) return HeardFootstep.None; // 隠れている間は聞こえない

        float distance = Vector3.Distance(self.position, player.position);
        if (distance < walkHearingRange)
        {
            if (playerBase.IsRunningNow) return HeardFootstep.RunNear;
            if (playerBase.IsWalkingNow) return HeardFootstep.Walk;
        }
        else if (distance < runHearingRange && playerBase.IsRunningNow)
        {
            return HeardFootstep.RunFar;
        }

        return HeardFootstep.None;
    }
}
