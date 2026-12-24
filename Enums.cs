// The kinds of bird are the Species class (Species.cs), with the built-in ones in Birds.cs.
public enum BirdState
{
    Arriving,     // walking in from the world edge or flying down from the sky
    Wandering,    // hopping around, flocking, pecking
    SeekingFood,  // hungry and heading to a food pile
    Eating,
    Leaving       // flying away for good
}

// How a bird gets around on the ground. Hoppers move in bursts; walkers move steadily.
public enum Gait
{
    Hop,
    Walk
}

// What a bird's body is doing right now. The mover sets it; BirbAnimator decides how it looks.
public enum BirdPose
{
    Idle,         // standing still
    Hop,          // getting around in little hops
    Walk,         // getting around one step at a time
    Peck,         // head down at the ground or at food
    LookAround,   // standing still, turning its head
    Fly,
    Roost,        // asleep for the night: fluffed up, head tucked, eyes shut
    Sip,          // drinking at the pool's edge: head down to scoop, then up to swallow
    Bathe,        // crouched in the shallows, wings fluttering
    ShakeOff,     // just out of a bath: fluffed up and shivering the water off
    Squabble,     // squaring up to another bird over fresh seed: puffed up, wings half open and flicking, head jabbing
    // The four below go with Bird.Acts.cs
    Greet,        // a regular is back: a wing stretch, then a tail flick
    Fright,       // thin, tall and dead still
    Relief,       // the fright is over: a big shake, then a fluff that settles
    Delight       // its favorite seed: two happy hops, then a tail wag
}
