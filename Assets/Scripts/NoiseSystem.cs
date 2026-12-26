using UnityEngine;

/// <summary>Turns the player's gait into noise on SceneBootstrap.</summary>
public class NoiseSystem : MonoBehaviour
{
    // Walking alone levels out below the 70 threshold. Sprinting does not.
    const float WalkCeiling = 45f, SprintNoise = 22f, KeenSprintNoise = 33f;

    public GameDirector game;
    public SceneBootstrap shift;

    void Update()
    {
        if (game.State != GameState.Playing && game.State != GameState.Puzzle) return;
        switch (game.player.CurrentGait)
        {
            case PlayerController.Gait.Sprint:
                shift.AddNoise((game.KeenBubu ? KeenSprintNoise : SprintNoise) * Time.deltaTime);
                break;
            case PlayerController.Gait.Walk when shift.noiseLevel < WalkCeiling:
                shift.AddNoise(9f * Time.deltaTime);
                break;
            case PlayerController.Gait.Walk:
                shift.DecayNoise(4f * Time.deltaTime);
                break;
            default:
                shift.DecayNoise(11f * Time.deltaTime);
                break;
        }
    }
}
