using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 恐竜のアニメーション再生。Animator のステート名をこのクラスの外に出さないための窓口。
/// </summary>
public class DinosaurAnimationManager : MonoBehaviour
{
    private Animator animator;

    private void Awake()
    {
        animator = GetComponent<Animator>();
    }

    public void PlayWalk()
    {
        animator.Play("Walk");
    }

    public void PlayRun()
    {
        animator.Play("Run");
    }

    public void PlayRoar()
    {
        animator.Play("Roar");
    }

    public void PlayLeap()
    {
        // Y軸の向きを180度にする（X, Zは今の値のまま）
        Vector3 currentEulerAngles = transform.eulerAngles;
        transform.eulerAngles = new Vector3(currentEulerAngles.x, 180f, currentEulerAngles.z);

        animator.Play("Leap");
    }

    public void PlaySniff()
    {
        animator.Play("Sniff");
    }

    public void PlayIdle()
    {
        animator.Play("Idle");
    }
    public void PlayFighting()
    {
        animator.SetTrigger("Fighting");
    }

    public void PlayDeath()
    {
        animator.SetTrigger("Death");
    }
}
