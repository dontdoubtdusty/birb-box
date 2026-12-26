using System.Numerics;

// A place a bird has learned you feed it: where it finished a meal of seed you poured. Saved, and carried by regulars.
public class FeedingSpot
{
    public Vector3 Spot { get; set; }      // on the ground (Y is 0)
    public float Strength { get; set; }    // meals of your seed it has had here, fading a little each visit
}

// Learned feeding spots (Core 1, 5.47.0), a partial class with Bird.cs:
// - Learning: a full meal that was your seed adds a spot, or strengthens (and nudges over) one close by. At most MaxSpots.
// - Coming back: a returning regular flies straight to its strongest spot (BirdSpawner.SpawnArrival).
// - Checking: a hungry bird with no seed in reach flies over to look at a spot, not too often (TryFindFood); with
//   none to check it flies to seed farther off.
// - Choosing: seed at one of its spots counts as closer (BirdMover.FindNearestFood).
// - Telling: a regular or named bird going to a spot gets one log line per visit.
public partial class Bird
{
    public IReadOnlyList<FeedingSpot> Spots => spots;
    private readonly List<FeedingSpot> spots = new();
    private const int MaxSpots = 3;
    private const float SpotMerge = 3f;           // a meal this close to a spot strengthens it instead of adding a new one
    private const float SpotNudge = 0.3f;         // share of the way a spot moves toward a new meal there
    private const float MaxStrength = 6f;
    private const float VisitFade = 0.8f;         // strengths times this at each new visit, so old habits fade
    private const float ForgetBelow = 0.4f;       // a spot this faint is forgotten
    private const float UsualStrength = 2f;       // from here on the log says "as always"
    public const float SpotReach = 2.5f;          // seed this close to a spot counts as at it
    public const float SpotPull = 1.6f;           // seed at a spot counts as this many times closer
    private const float SpotCheckRest = 45f;      // seconds between flights to check a spot
    private const float SpotCheckSpeed = 3.6f;
    private float spotCheckTimer;
    private bool spotToldThisVisit;               // the one log line a visit about going to a spot
    private bool ateYoursThisMeal;                // this meal had a bite of seed you poured

    // The strongest spot, or null when it has learned none.
    public FeedingSpot? BestSpot => spots.MaxBy(spot => spot.Strength);

    // Whether a point is at one of its spots.
    public bool AtSpot(Vector3 point)
    {
        foreach (FeedingSpot spot in spots)
        {
            if (MathEx.FlatDistance(spot.Spot, point) <= SpotReach) return true;
        }
        return false;
    }

    private void TickSpots(float dt) => spotCheckTimer = MathF.Max(0f, spotCheckTimer - dt);

    // It finished a meal of your seed here: strengthen the spot close by, or learn a new one (the weakest goes past MaxSpots;
    // on a tie an old spot goes, so a habit isn't pushed out by a one-off).
    private void LearnSpot(Vector3 at)
    {
        Vector3 flat = new(at.X, 0f, at.Z);
        FeedingSpot? near = spots.Where(spot => MathEx.FlatDistance(spot.Spot, flat) < SpotMerge)
                                 .MinBy(spot => MathEx.FlatDistance(spot.Spot, flat));
        if (near != null)
        {
            near.Spot = Vector3.Lerp(near.Spot, flat, SpotNudge);
            near.Strength = MathF.Min(MaxStrength, near.Strength + 1f);
            return;
        }
        spots.Add(new FeedingSpot { Spot = flat, Strength = 1f });
        if (spots.Count > MaxSpots) spots.Remove(spots.MinBy(spot => spot.Strength)!);
    }

    // A new visit: every spot fades a little, and the faintest are forgotten.
    private void FadeSpots()
    {
        foreach (FeedingSpot spot in spots) spot.Strength *= VisitFade;
        spots.RemoveAll(spot => spot.Strength < ForgetBelow);
        spotToldThisVisit = false;
    }

    // Hungry with no seed in reach: it flies over to look at its strongest spot that it isn't already standing at,
    // and makes that patch its home for now. False when there's none to check or it checked one a moment ago.
    private bool TryCheckSpot()
    {
        if (spots.Count == 0 || spotCheckTimer > 0f) return false;
        spotCheckTimer = SpotCheckRest;

        FeedingSpot? spot = spots.Where(s => !Mover.IsCloseTo(s.Spot, SpotReach)).MaxBy(s => s.Strength);
        if (spot == null) return false;

        Vector3 landing = World.Instance.PullInside(spot.Spot + new Vector3(Rng.Range(-1f, 1f), 0f, Rng.Range(-1f, 1f)), 2f);
        Mover.FlitTo(landing, SpotCheckSpeed);
        SetHome(landing);
        TellSpot($"{Name} went to look for seed at {PlaceName(spot)}{(spot.Strength >= UsualStrength ? ", where you usually feed it" : "")}.");
        return true;
    }

    // A returning regular: the log line for flying straight to its spot (BirdSpawner writes it), and that patch becomes its home.
    public string ComeBackToSpot(FeedingSpot spot)
    {
        SetHome(spot.Spot);
        spotToldThisVisit = true;
        return $"{Name} is back, and flew straight to {PlaceName(spot)}{(spot.Strength >= UsualStrength ? ", as always" : "")}.";
    }

    // One line a visit, and only for birds you'd know: regulars and the ones you named.
    private void TellSpot(string line)
    {
        if (spotToldThisVisit || (Visits < 2 && !IsNamed)) return;
        spotToldThisVisit = true;
        EventLog.Add(line);
    }

    // "the Almoner's Tray" when a feeder stands at the spot, else a plain description.
    private static string PlaceName(FeedingSpot spot)
    {
        Feeder? feeder = World.Instance.GetAllEntities<Feeder>()
            .Where(f => MathEx.FlatDistance(f.Position, spot.Spot) <= SpotReach)
            .MinBy(f => MathEx.FlatDistance(f.Position, spot.Spot));
        return feeder != null ? $"the {feeder.Info.Name}" : "the spot where you fed it";
    }

    // Copies for the save, so a regular's saved spots never share objects with a bird in the world.
    private List<FeedingSpot>? SaveSpots() =>
        spots.Count > 0 ? spots.Select(s => new FeedingSpot { Spot = s.Spot, Strength = s.Strength }).ToList() : null;

    private void RestoreSpots(List<FeedingSpot>? saved)
    {
        if (saved == null) return;
        spots.AddRange(saved.Where(s => s.Strength > 0f).Take(MaxSpots)
                            .Select(s => new FeedingSpot { Spot = new Vector3(s.Spot.X, 0f, s.Spot.Z), Strength = MathF.Min(s.Strength, MaxStrength) }));
    }
}
