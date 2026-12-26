// How the garden's birds spend their time awake, counted after every step of a playtest run (PlaytestBot) for its report:
// sitting up on a rock, in the air, at seed. Also meals finished, birds that left hungry and how full the rocks get.
// Birds coming in, leaving or asleep are not counted. It only looks: it changes nothing and draws no random numbers.
public class BirdTimes
{
    private double awake, sitting, flying, atSeed;        // bird-seconds
    private double rockTime, fullRockTime;                // rock-seconds, and those with no room for one more
    private int sits, meals, leftHungry;
    private readonly HashSet<Bird> sittingNow = new();
    private readonly Dictionary<Bird, BirdState> lastState = new();

    // Adds the time since the last step.
    public void Count(double seconds)
    {
        if (seconds <= 0) return;
        IReadOnlyList<Bird> birds = World.Instance.GetAllEntities<Bird>();
        foreach (Bird bird in birds)
        {
            BirdState before = lastState.GetValueOrDefault(bird, bird.State);
            lastState[bird] = bird.State;
            if (before == BirdState.Eating && bird.State != BirdState.Eating && bird.Hunger >= bird.Nature.FullAt - 0.01f) meals++;

            bool up = bird.Mover.IsSittingUp && !bird.Asleep;
            if (!up) sittingNow.Remove(bird);
            else if (sittingNow.Add(bird)) sits++;

            if (bird.Asleep || bird.State is BirdState.Arriving or BirdState.Leaving) continue;
            awake += seconds;
            if (up) sitting += seconds;
            else if (bird.Pose == BirdPose.Fly) flying += seconds;
            else if (bird.State is BirdState.SeekingFood or BirdState.Eating) atSeed += seconds;
        }
        foreach (Bird gone in lastState.Keys.Except(birds).ToList())
        {
            lastState.Remove(gone);
            sittingNow.Remove(gone);
        }

        foreach (Rock rock in World.Instance.GetAllEntities<Rock>())
        {
            rockTime += seconds;
            if (birds.Count(bird => bird.Mover.PerchRock == rock) >= rock.PerchRoom) fullRockTime += seconds;
        }
    }

    // A new line in the game's log: birds that leave hungry are only told apart there.
    public void ReadLogLine(string line)
    {
        if (line.Contains("got too hungry and left")) leftHungry++;
    }

    // The lines for the report.
    public IEnumerable<string> Lines()
    {
        string Share(double part, double whole) => $"{(whole > 0 ? part / whole : 0):0.0%}";
        yield return $"awake {awake / 3600:0.0} bird-hours: sitting up on a rock {Share(sitting, awake)}, in the air {Share(flying, awake)}, at seed or walking to it {Share(atSeed, awake)}";
        yield return $"sat up on a rock {sits} times, {(sits > 0 ? sitting / sits : 0):0.0} s each; rocks full {Share(fullRockTime, rockTime)} of the time";
        yield return $"meals finished {meals}, left hungry {leftHungry}";
    }
}
