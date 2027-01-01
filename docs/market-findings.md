# Market findings, 31 Dec 2026 (Conquerors of Wraeclast, patch 1.0.x)

## How far to trust this
- "Sold" items are poe2fun.com's guess from listings that disappeared; the price is the last asking price. 465 rares, all 1-5 Divine, under three weeks into the league.
- No cheap or unsold items to compare against, so a stat being common here does not prove it raises the price.
- Weak items do appear at 1 Divine. Don't tune thresholds to the weakest of them.

## Rates and data sources
- 1 Divine ~ 18 Chaos ~ 340-360 Exalted (Exalted moving fast; fetch live).
- Completed currency volume, official, no key: https://web.poecdn.com/api/currency-exchange/poe2/<hour timestamp>
- No official feed of gear listings. The trade2 API is undocumented; GGG's developer docs do not permit reverse-engineering it.

## Game facts that affect pricing
- Item level caps mod tiers (body armour flat life: T1 needs ilvl 80, T2 75, T3 70).
- A corruption's added stat is copied as an "(enchant)" line; the site files it as enchant.stat_N.
- Corruption rolls buyers may want: boots movement speed; gloves +1 melee skills; amulet +1 all skills; helmet +minion skills or Spirit; body armour +1% max resistances; weapons physical % or attack speed.

## What was checked against the app
- Before: 27% of these items read "low value", 39 of them "salvage/disenchant". Many had +2/+3 skill levels: now never marked to destroy (25 remain).
- Slot thresholds were left alone: the sample is too noisy to justify moving them.

## To do next time
- Sample the same pages over several days, and collect cheap listings too, before changing any weight.
- Not covered by any evidence: charms, flasks, tablets, and price effects of sockets or quality.

## Stats on the sold items
Per class: count, DPS/defence (lower quartile/median), then share of items with each stat and its median value.

```
== amulets n=29 corrupted=2 
   51% 47 +# to Spirit
   37% 142 +# to maximum Mana
   34% 36 +#% to Fire Resistance
   31% 31 +#% to Lightning Resistance
   31% 28 +#% to Cold Resistance
   31% 69 +# to maximum Energy Shield
   27% 98 +# to maximum Life
   24% 14 +#% to all Elemental Resistances
   20% 39 #% increased Spell Damage
  ench: Allocates Warlord Leader x1; Allocates Sand in the Eyes x1; Allocates Hunting Companion x1; Allocates Apocalypse x1
== belts n=8 corrupted=0 
  100% 132 +# to maximum Life
   62% 35 +#% to Cold Resistance
   50% 34.5 +#% to Fire Resistance
   25% 277.5 +# to Armour
   25% 175.5 +# to Stun Threshold
   25% 24.5 #% increased Flask Life Recovery rate
   25% 34 +#% to Lightning Resistance
   25% 37 # to # Physical Thorns damage
   25% 21.5 #% increased Charm Effect Duration
== body-armour n=15 corrupted=3 ev:6@1114/1362 es:15@286/432 ar:3@440/463
  113% 45 +# to maximum Energy Shield
   60% 83 #% increased Energy Shield
   53% 141 +# to Evasion Rating
   53% 84 #% increased Evasion and Energy Shield
   46% 33 +#% to Fire Resistance
   40% 176 +# to maximum Life
   33% 54 +# to Spirit
   33% 30 +# to Intelligence
   33% 33 +#% to Lightning Resistance
  ench: 13% reduced Attribute Requirements x1; +40 to maximum Life x1
== boots n=17 corrupted=2 es:11@145/229 ar:6@352/521
  100% 30 #% increased Movement Speed
   58% 86.5 #% increased Energy Shield
   58% 32.5 +#% to Fire Resistance
   52% 30 +#% to Lightning Resistance
   41% 52 +# to maximum Energy Shield
   35% 127.5 +# to maximum Life
   29% 246 +# to Stun Threshold
   29% 47 #% increased Armour
   23% 19.5 +#% to Chaos Resistance
== bows n=21 corrupted=2 dps:21@206/363
   85% 140.5 #% increased Physical Damage
   61% 29 Adds # to # Physical Damage
   52% 17 #% increased Attack Speed
   42% 138 +# to Accuracy Rating
   42% 31 +# to Dexterity
   33% 15 Companions have #% increased Attack Speed
   28% 48.5 Adds # to # Lightning Damage
   23% 2 +# to Level of all Attack Skills
   23% 7.84 Leeches #% of Physical Damage as Mana
  ench: Adds 7 to 18 Chaos damage x1; Adds 2 to 38 Lightning Damage x1
== crest-shields n=2 corrupted=0 ar:2@635/739 es:2@173/211
  100% 120 #% increased Armour and Energy Shield
  100% 18 +#% to all Elemental Resistances
  100% 162 +# to Stun Threshold
  100% 136 +# to Armour
  100% 40 +# to maximum Energy Shield
   50% 165 +# to maximum Life
   50% 27 +#% to Chaos Resistance
   50% 1 +#% to all Maximum Elemental Resistances
   50% 40 +#% to Cold Resistance
== crossbows n=21 corrupted=1 dps:21@549/585
   76% 128 #% increased Physical Damage
   57% 30.25 Adds # to # Physical Damage
   57% 118.25 Adds # to # Fire Damage
   52% 89 +# to Accuracy Rating
   42% 4 +# to Level of all Projectile Skills
   33% 17 #% increased Attack Speed
   33% 86.5 Adds # to # Cold Damage
   28% 3 +# to Level of all Attack Skills
   23% 138.5 Adds # to # Lightning Damage
  ench: 46% increased Elemental Damage with Attacks x1
== daggers n=30 corrupted=6 dps:30@339/383
   63% 108 #% increased Physical Damage
   60% 24 #% increased Attack Speed
   50% 52 Adds # to # Lightning Damage
   43% 42.5 Adds # to # Cold Damage
   40% 29.5 Gain # Mana per enemy killed
   40% 30.25 Adds # to # Physical Damage
   40% 53.5 Adds # to # Fire Damage
   36% 122 +# to Accuracy Rating
   23% 41 #% increased Critical Hit Chance
  ench: Adds 1 to 43 Lightning Damage x1; Adds 12 to 17 Cold Damage x1
== foci n=12 corrupted=2 es:12@116/206
  100% 97.5 +# to maximum Mana
   66% 1 +# to Level of all Spell Skills
   66% 79 +# to maximum Energy Shield
   66% 59 #% increased Energy Shield
   58% 33 +#% to Cold Resistance
   41% 36 +#% to Lightning Resistance
   33% 33.5 +#% to Fire Resistance
   33% 30.5 +# to Intelligence
   25% 31 #% increased Mana Regeneration Rate
  ench: 23% increased Spell Damage x1; 17% reduced Attribute Requirements x1
== gloves n=18 corrupted=1 es:18@54/89 ar:6@101/137
   61% 111 +# to maximum Life
   55% 76 #% increased Energy Shield
   38% 39 +#% to Lightning Resistance
   38% 2 +# to Level of all Melee Skills
   33% 50.5 +# to maximum Energy Shield
   27% 13 Adds # to # Physical Damage to Attacks
   27% 35 +#% to Cold Resistance
   22% 21 +#% to Chaos Resistance
   22% 38 +#% to Fire Resistance
== helmets n=9 corrupted=4 es:9@364/390
  133% 77 #% increased Energy Shield
  100% 60 +# to maximum Energy Shield
   77% 37 +# to maximum Mana
   55% 31 +# to Intelligence
   55% 38 +#% to Fire Resistance
   44% 17.5 #% increased Rarity of Items found
   44% 33 +#% to Cold Resistance
   33% 40 +#% to Lightning Resistance
   33% 47 +# to maximum Life
  ench: 18% reduced Attribute Requirements x1; 25% increased Life Regeneration rate x1
== jewels n=36 corrupted=6 
   13% 0 Upgrades Radius to Medium
   11% 17 #% increased Critical Damage Bonus
   11% 3.5 #% increased Attack Speed
   11% 16.5 #% increased maximum Energy Shield
   11% 5 Notable Passive Skills in Radius also grant #% increased Magnitude of Ailments you inflict
    8% 11 #% increased Attack Damage
    8% 11 Minions deal #% increased Damage
    8% 2 Notable Passive Skills in Radius also grant #% increased Attack Speed
    8% 2 Small Passive Skills in Radius also grant #% increased Life Recovery from Flasks
  ench: +8% to Cold Resistance x1
== one-hand-maces n=18 corrupted=1 dps:18@287/336
   72% 132 #% increased Physical Damage
   44% 24.5 #% increased Attack Speed
   44% 164 +# to Accuracy Rating
   38% 29 Adds # to # Physical Damage
   38% 3 +# to Level of all Melee Skills
   33% 38.75 Adds # to # Fire Damage
   33% 76.5 #% increased Elemental Damage with Attacks
   33% 61.75 Adds # to # Cold Damage
   33% 51.75 Adds # to # Lightning Damage
== one-hand-swords n=13 corrupted=1 dps:13@238/363
   69% 89 #% increased Physical Damage
   61% 31.25 Adds # to # Physical Damage
   38% 73 +# to Accuracy Rating
   38% 25 Gain # Mana per enemy killed
   38% 17 #% increased Attack Speed
   38% 55 Adds # to # Fire Damage
   38% 42 #% increased Critical Hit Chance
   30% 9.315 Leeches #% of Physical Damage as Life
   30% 6.675 Leeches #% of Physical Damage as Mana
  ench: Adds 1 to 42 Lightning Damage x1
== quarterstaves n=26 corrupted=1 dps:26@433/559
   57% 152 #% increased Physical Damage
   57% 76.5 Adds # to # Lightning Damage
   53% 29.5 Adds # to # Physical Damage
   46% 25 #% increased Attack Speed
   38% 98.75 Adds # to # Fire Damage
   38% 69.75 Adds # to # Cold Damage
   38% 28 Gain # Mana per enemy killed
   34% 5 +# to Level of all Melee Skills
   34% 3 +# to Level of all Attack Skills
== quivers n=15 corrupted=2 
   73% 39 #% increased Damage with Bow Skills
   66% 27 +# to Dexterity
   66% 1 +# to Level of all Projectile Skills
   53% 14.25 Adds # to # Physical Damage to Attacks
   46% 14 #% increased Attack Speed
   46% 32 #% increased Projectile Speed
   40% 19 Adds # to # Fire damage to Attacks
   33% 22.5 Adds # to # Lightning damage to Attacks
   26% 31 #% increased Critical Damage Bonus for Attack Damage
== rings n=46 corrupted=1 
   34% 16 Adds # to # Physical Damage to Attacks
   32% 97 +# to maximum Mana
   28% 36 +#% to Fire Resistance
   28% 17 #% increased Rarity of Items found
   26% 105.5 +# to maximum Life
   26% 30.5 +# to Dexterity
   26% 26 +# to Strength
   23% 32 +#% to Cold Resistance
   21% 23.5 +# to Intelligence
  ench: +42 to Intelligence x1
== sceptres n=18 corrupted=1 
   72% 64 +# to maximum Mana
   61% 52 #% increased Spirit
   38% 12 Allies in your Presence have #% increased Attack Speed
   38% 14 Allies in your Presence Regenerate # Life per second
   38% 38 Minions have #% increased maximum Life
   33% 66 Allies in your Presence deal #% increased Damage
   33% 3 +# to Level of all Minion Skills
   27% 15.5 Allies in your Presence deal # to # added Attack Fire Damage
   27% 29 +# to Intelligence
== spears n=7 corrupted=0 dps:7@246/328
   71% 72 #% increased Physical Damage
   71% 153 +# to Accuracy Rating
   57% 23 #% increased Attack Speed
   57% 83.75 Adds # to # Lightning Damage
   28% 37 Adds # to # Physical Damage
   28% 53 Gain # Life per enemy killed
   28% 26.75 Adds # to # Cold Damage
   28% 3 +# to Level of all Melee Skills
   28% 61.5 #% increased Critical Hit Chance
== staves n=17 corrupted=0 
   88% 69 #% more Spell Damage
   76% 35 #% increased Cast Speed
   58% 79 #% increased Mana Regeneration Rate
   41% 73 +# to maximum Mana
   41% 4 +# to Level of all Spell Skills
   41% 4 +# to Level of all Chaos Spell Skills
   35% 51 Gain # Life per enemy killed
   29% 56 Gain #% of Damage as Extra Lightning Damage
   29% 13 Gain #% of Elemental Damage as Extra Cold Damage
== talismans n=2 corrupted=0 dps:2@222/256
  100% 117.5 #% increased Elemental Damage with Attacks
  100% 55.5 Adds # to # Fire Damage
   50% 41.5 Adds # to # Lightning Damage
   50% 5 +# to Level of all Melee Skills
   50% 31 #% chance when you gain a Power Charge to gain an additional Power Charge
   50% 29 #% increased bonuses gained from Shapeshifting forms
   50% 43 Gain # Life per enemy killed
   50% 8.82 Leeches #% of Physical Damage as Mana
   50% 43 Gain # Mana per enemy killed
== targes n=1 corrupted=0 ar:1@762/762 ev:1@691/691
  100% 44 Hits against you have #% reduced Critical Damage Bonus
  100% 145 +# to Armour
  100% 131 +# to Evasion Rating
  100% 83 #% increased Armour and Evasion
  100% 197 +# to maximum Life
  100% 43 +#% to Fire Resistance
  100% 0 Shield Skills fully Break Armour when they Heavy Stun targets
== tower-shields n=15 corrupted=5 ar:15@937/1209
  100% 95 #% increased Armour
   86% 254 +# to Armour
   60% 34 +#% to Lightning Resistance
   46% 166 +# to maximum Life
   46% 90 +# to Stun Threshold
   46% 40 +#% to Fire Resistance
   33% 22 +#% to Chaos Resistance
   33% 31 +# to Strength
   26% 40.5 +#% of Armour also applies to Elemental Damage
  ench: 19% increased Armour x1
== traps n=8 corrupted=0 dps:8@367/631
  100% 151.5 #% increased Physical Damage
   62% 34 Adds # to # Physical Damage
   50% 299.5 +# to Accuracy Rating
   50% 3 +# to Level of all Attack Skills
   37% 25 #% increased Cooldown Recovery Rate for throwing Traps
   37% 5 Grants # Life per Enemy Hit
   37% 57 Adds # to # Lightning Damage
   37% 18 #% increased Attack Speed
   25% 20 #% reduced Attribute Requirements
== two-hand-maces n=17 corrupted=4 dps:17@471/560
  129% 128.5 #% increased Physical Damage
   70% 156 +# to Accuracy Rating
   52% 36 Adds # to # Physical Damage
   52% 4 +# to Level of all Melee Skills
   52% 15 #% reduced Attack Speed
   35% 6.975 Leeches #% of Physical Damage as Mana
   35% 3 +# to Level of all Attack Skills
   29% 61 Causes #% increased Stun Buildup
   29% 28 +# to Strength
== two-hand-swords n=18 corrupted=1 dps:18@354/461
   83% 101 #% increased Physical Damage
   66% 32 Adds # to # Physical Damage
   44% 131.5 +# to Accuracy Rating
   38% 3 +# to Level of all Attack Skills
   38% 60 Adds # to # Lightning Damage
   33% 16.5 #% increased Attack Speed
   33% 26.5 +# to Dexterity
   33% 3.5 +# to Level of all Melee Skills
   27% 51 Adds # to # Fire Damage
== wands n=20 corrupted=2 
   65% 41 #% more Spell Damage
   65% 127 +# to maximum Mana
   40% 24 #% increased Cast Speed
   35% 2 +# to Level of all Spell Skills
   35% 27 +# to Intelligence
   30% 18 Gain # Mana per enemy killed
   30% 4 +# to Level of all Lightning Spell Skills
   30% 25 Gain #% of Damage as Extra Fire Damage
   25% 26 Gain #% of Damage as Extra Cold Damage
== waystones n=6 corrupted=6 
   83% 33 Players gain #% reduced Flask Charges
   66% 0 Area has patches of Ignited Ground
   66% 15 Monsters deal #% of Damage as Extra Fire
   50% 16 Monsters have #% chance to inflict Bleeding on Hit
   50% 92 Monsters have #% increased Stun Buildup
   50% 17 #% increased Monster Damage
   50% 28 Monsters Break Armour equal to #% of Physical Damage dealt
   33% 106 Monster have #% increased Elemental Ailment Application
   33% 21.5 #% more Monster Life
```

## Belts (added later)
- PoE2DB (poe2db.tw/us/Belts): flat life tops out at 160-179 (item level 65); 120-139 needs 54.
- Life is the main belt stat (user's judgement, and on every sold belt). The app treats 120+ as high: blue says craft, rare is never "low value".
