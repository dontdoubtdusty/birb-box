# Min-Max Max: Birb Cube 5.79.0, 2026-12-23 (first run)

Min-Max Max, Birb Cube 5.79.0 Alpha (working tree). Read the prices, tiers, ledger, drops and refill in code. Then played two plans with the Stress Test bot in a scratch copy, seeds 1 to 4, 180 sim minutes each, next to the normal bot. Four worlds is a small sample.

## Best strategy: trade down, buy the lure first
The lure jar costs 20 feathers of **any** tier (`ShelfItem.LureCratePrice`), and the ledger gives 3 Common for 1 Uncommon. So 7 Uncommon Feathers become 21 Common and pay for it: a third of the price. Uncommons are nearly as easy to get (Gildfinches drop 0.7 times as often as common birds, for a feather worth three).

| First Frostcrest | Seed 1 | Seed 2 | Seed 3 | Seed 4 |
|---|---|---|---|---|
| Normal bot | 2:35 | 1:46 | none in 3 h | 2:26 |
| Trade down, lure first | 1:03 | 1:17 | 2:13 | 1:03 |

The first feeder came at about the same time either way (within 5 minutes). Part of the gain is buying the lure before anything else, not only the trade; the two were not split. The target was a few sessions, 3 to 5 hours.

## Exploits and dead options, worst first

1. **"Any tier" ignores what a feather is worth.** `FeatherPurse.TrySpendAny` and `Ledger`. Close it by counting value (Common 1, Uncommon 3, Rare 9) with a higher price, or by pricing the lure in Uncommons.
2. **The first Rare Feather makes the lure dearer.** Once you hold one, Blue Barley leaves the crate (`SeedStore.StockLureCrate`) and costs 5 Rare on the shelf (`Seeds.cs`, jarPrice 5), which is 45 Commons through the ledger, against 20. It punishes the moment you were working toward. Buy the crate jar before picking up your first Rime Feather.
3. **Renaming a bird gives it 1.5 times the feathers, for free** (`Bird.cs:757`, the same bonus regulars get). Naming every bird on arrival changed feathers in 3 hours by +17%, +10%, -29% and +11%: a real rule, but too noisy here to call a winning plan. It rewards caring about birds, so it may be fine as it is.
4. **4x speed is always right for income.** Everything runs on game time and nothing is lost by it. Normal for a cozy game; noted, not a problem.

## Choices that held up
- Tray against Turret: doves need the tray, finches prefer the tube, and they cost different feathers.
- Jar against sack: a sack is five jars for the price of four, but ties up 8 feathers.
- The ledger has no buy-sell loop: 3 for 1 both ways, no profit.
- Seed roughly pays for itself and no more: a jar costs 2 feathers, and about ten meals drop about 2.2, before spoilage.

MAX BROKE IT
