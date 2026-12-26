using UnityEngine;

/// <summary>Drives MascotAnimator.controller. The clips come from tools/blender/animate.py.</summary>
public class MascotAnimator
{
    public const string Idle = "Idle_Twitch", Walk = "Walk_Limp", Run = "Run_Chase", Jumpscare = "Jumpscare_Attack";
    // The ground speed at which the feet of each clip do not slide.
    const float WalkPace = 1.06f, RunPace = 3.2f;

    static readonly int SpeedId = Animator.StringToHash("Speed"), ChasingId = Animator.StringToHash("IsChasing"),
        JumpscareId = Animator.StringToHash("TriggerJumpscare"), PaceId = Animator.StringToHash("Pace");

    readonly Animator animator;

    public MascotAnimator(Animator animator) => this.animator = animator;

    public void Move(float speed, bool chasing)
    {
        animator.SetFloat(SpeedId, speed);
        animator.SetBool(ChasingId, chasing);
        animator.SetFloat(PaceId, speed < 0.1f ? 1f : Mathf.Clamp(speed / (chasing ? RunPace : WalkPace), 0.7f, 1.7f));
    }

    public void Attack()
    {
        // The trigger waits for a transition that is already running, so that one is cut short.
        if (animator.IsInTransition(0)) animator.Play(Jumpscare, 0, 0f);
        else animator.SetTrigger(JumpscareId);
    }

    /// <summary>Back to the idle state at once.</summary>
    public void Restart()
    {
        animator.Rebind();
        animator.Update(0f);
    }

    public void Advance(float seconds) => animator.Update(seconds);

    /// <summary>Shows one moment of a clip, for still pictures.</summary>
    public void Pose(string state, float seconds)
    {
        animator.Play(state, 0, 0f);
        animator.Update(0f);
        animator.Update(seconds);
    }

    public bool Is(string state) => animator.GetCurrentAnimatorStateInfo(0).IsName(state) && !animator.IsInTransition(0);
    public bool GoingTo(string state) => Is(state) || (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).IsName(state));
}
