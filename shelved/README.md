# Shelved

Features put away for now. Nothing here is compiled or shipped (`BirdsApp.csproj` leaves this folder out).

- `mini-tv/`: the mini TV that could stand in the radio's place (5.39 to 5.93). Shelved 2026-12-26 in 5.94.0; owner: "a novelty that doesn't really work and detracts".
  - `Tv.cs`, `TvChannels.cs`, `TvPlayer.cs`: the TV itself. `TableSet.cs`: the interface the radio and the TV shared.
  - `taken-out.diff`: every line removed from the rest of the game, including the two VLC packages. It won't apply cleanly once those files move on; read it as a list of what to wire up again.
  - The wiki page is in git: `git show d9fef1a:resources/wiki.txt`, section `tv`.
- `ledger/`: the book on the store's counter that traded feathers, 3 of one kind for 1 of the next (to 5.94). Shelved 2026-12-26 in 5.95.0. Claude suggested it, since the lure crate takes any mix at the same rate; the owner picked it.
- `murmuration/`: the big passing flock that ate the seed on the ground (5.22 to 5.94). Shelved 2026-12-26 in 5.95.0. Claude suggested it as the weakest of three; the owner picked it. The planned migration stopover would start from it.
  - `ledger-and-murmuration-taken-out.diff`: every line removed from the rest of the game for both. Read it as a list, as above.
  - The wiki pages are in git: `git show 43c72aa:resources/wiki.txt`, sections `ledger` and `murmuration`.
