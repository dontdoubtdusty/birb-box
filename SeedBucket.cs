// The mixing bucket. Poured seed sits in layers, in the order it went in.
// Stirring blends every layer into one mix at the bottom; seed poured after that
// forms new layers on top until the next stir.
public class SeedBucket
{
    public const float Capacity = 100f;

    public class Layer
    {
        public SeedType Seed;
        public float Amount;

        public Layer(SeedType seed, float amount)
        {
            Seed = seed;
            Amount = amount;
        }
    }

    // Unstirred seed, bottom to top. Pouring the same seed twice in a row grows one layer.
    public List<Layer> Layers { get; } = new();

    // Stirred seed, as an amount per seed type.
    public Dictionary<SeedType, float> Mixed { get; } = new();

    public float MixedTotal => Mixed.Values.Sum();
    public float Total => MixedTotal + Layers.Sum(layer => layer.Amount);
    public bool IsFull => Total >= Capacity - 0.01f;
    public bool IsEmpty => Total <= 0f;

    // Goes up on every change, so the panel knows when to redraw the speckles and redo the prediction.
    public int Version { get; private set; }

    // Returns how much actually went in, since a nearly full bucket takes less.
    public float Pour(SeedType seed, float amount)
    {
        amount = MathF.Min(amount, Capacity - Total);
        if (amount <= 0f) return 0f;

        Layer? top = Layers.Count > 0 ? Layers[Layers.Count - 1] : null;
        if (top != null && top.Seed == seed)
        {
            top.Amount += amount;
        }
        else
        {
            Layers.Add(new Layer(seed, amount));
        }
        Version++;
        return amount;
    }

    // The color of the seed the next scoop brings: the top layer's, or the stirred mix's average. Black when empty.
    public Raylib_cs.Color NextColor()
    {
        if (Layers.Count > 0) return Seeds.Get(Layers[Layers.Count - 1].Seed).Color;
        return MixColor();
    }

    // The stirred mix's average color. Black when there is none.
    private Raylib_cs.Color MixColor()
    {
        float total = MixedTotal;
        if (total <= 0.01f) return Raylib_cs.Color.Black;
        System.Numerics.Vector3 sum = System.Numerics.Vector3.Zero;
        foreach ((SeedType seed, float amount) in Mixed)
        {
            Raylib_cs.Color c = Seeds.Get(seed).Color;
            sum += new System.Numerics.Vector3(c.R, c.G, c.B) * amount;
        }
        sum /= total;
        return new Raylib_cs.Color((byte)sum.X, (byte)sum.Y, (byte)sum.Z, (byte)255);
    }

    // The seed as it lies in the bucket, bottom to top: the stirred mix, then each layer. From and To are amounts of seed.
    public IEnumerable<(float From, float To, Raylib_cs.Color Color)> Bands()
    {
        float at = MixedTotal;
        if (at > 0.01f) yield return (0f, at, MixColor());
        foreach (Layer layer in Layers)
        {
            yield return (at, at + layer.Amount, Seeds.Get(layer.Seed).Color);
            at += layer.Amount;
        }
    }

    // Which seed lies this far up (an amount of seed from the bottom). In the stirred mix, roll (0 to 1) picks one by its share.
    public SeedType SeedAt(float amount, float roll)
    {
        float at = MixedTotal;
        if (amount < at || Layers.Count == 0)
        {
            float left = roll * at;
            foreach ((SeedType seed, float share) in Mixed)
            {
                left -= share;
                if (left <= 0f) return seed;
            }
            return Mixed.Count > 0 ? Mixed.Keys.Last() : SeedType.Wild;
        }
        foreach (Layer layer in Layers)
        {
            at += layer.Amount;
            if (amount < at) return layer.Seed;
        }
        return Layers[^1].Seed;
    }

    // Scoops seed out of the top. Unstirred layers come out one seed at a time, so the pile is pure.
    // Once only the stirred mix is left, the pile gets every seed in the mix's proportions.
    public Dictionary<SeedType, float> Take(float amount)
    {
        Dictionary<SeedType, float> scoop = new();

        if (Layers.Count > 0)
        {
            Layer top = Layers[Layers.Count - 1];
            float taken = MathF.Min(amount, top.Amount);
            top.Amount -= taken;
            if (top.Amount <= 0.01f) Layers.RemoveAt(Layers.Count - 1);

            scoop[top.Seed] = taken;
            Version++;
            return scoop;
        }

        float mixedTotal = MixedTotal;
        if (mixedTotal <= 0.01f) return scoop;

        float share = MathF.Min(1f, amount / mixedTotal);
        foreach (SeedType seed in Mixed.Keys.ToList())
        {
            float taken = Mixed[seed] * share;
            scoop[seed] = taken;
            Mixed[seed] -= taken;
            if (Mixed[seed] <= 0.01f) Mixed.Remove(seed);
        }
        Version++;
        return scoop;
    }

    // Takes seed back out of the highest unstirred layer of that seed. Stirred seed can't be separated.
    // Returns how much came out.
    public float TakeBack(SeedType seed, float amount)
    {
        for (int i = Layers.Count - 1; i >= 0; i--)
        {
            Layer layer = Layers[i];
            if (layer.Seed != seed) continue;

            float taken = MathF.Min(amount, layer.Amount);
            layer.Amount -= taken;
            if (layer.Amount <= 0.01f)
            {
                Layers.RemoveAt(i);
                MergeLayersAt(i);
            }
            Version++;
            return taken;
        }
        return 0f;
    }

    // After a layer is removed, the layers that were above and below it may be the same seed. If so, they become one.
    private void MergeLayersAt(int i)
    {
        if (i <= 0 || i >= Layers.Count) return;
        if (Layers[i - 1].Seed != Layers[i].Seed) return;

        Layers[i - 1].Amount += Layers[i].Amount;
        Layers.RemoveAt(i);
    }

    public void Stir()
    {
        foreach (Layer layer in Layers)
        {
            Mixed.TryGetValue(layer.Seed, out float current);
            Mixed[layer.Seed] = current + layer.Amount;
        }
        Layers.Clear();
        Version++;
    }

    public void Empty()
    {
        Layers.Clear();
        Mixed.Clear();
        Version++;
    }

    // ---------------- SAVING (see SaveGame.cs) ----------------

    public BucketSave ToSave() => new()
    {
        Layers = Layers.Select(layer => new LayerSave { Seed = layer.Seed, Amount = layer.Amount }).ToList(),
        Mixed = new(Mixed),
    };

    public void Restore(BucketSave save)
    {
        Layers.Clear();
        Mixed.Clear();
        foreach (LayerSave layer in save.Layers) Layers.Add(new Layer(layer.Seed, layer.Amount));
        foreach ((SeedType seed, float amount) in save.Mixed) Mixed[seed] = amount;
        Version++;
    }

    public float AmountOf(SeedType seed)
    {
        Mixed.TryGetValue(seed, out float amount);
        foreach (Layer layer in Layers)
        {
            if (layer.Seed == seed) amount += layer.Amount;
        }
        return amount;
    }

    // Each bird's share of the attraction, adding up to 1.
    // A bird's score is the sum over seeds of (amount of that seed x how much the bird likes it).
    public Dictionary<Species, float> PredictBirds()
    {
        Dictionary<Species, float> scores = new();

        foreach (SeedType seed in Seeds.All)
        {
            float amount = AmountOf(seed);
            if (amount > 0f) Seeds.AddAttraction(scores, seed, amount);
        }
        float totalScore = scores.Values.Sum();

        if (totalScore <= 0f) return scores;

        foreach (Species bird in scores.Keys.ToList())
        {
            scores[bird] /= totalScore;
        }
        return scores;
    }
}
