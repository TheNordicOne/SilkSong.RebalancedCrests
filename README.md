# Rebalanced Crests

Rebalanced Crests with several tweaks and some new mechanics.

## Recommended: Nordic Mod Menu

This mod is made to look its best in [Nordic Mod Menu](https://thunderstore.io/c/hollow-knight-silksong/p/NordicMods/NordicModMenu/), and it is the most comfortable way to change the settings. Other mod menus and the config file work too.

[<img src="https://raw.githubusercontent.com/TheNordicOne/Silksong.RebalancedCrests/main/docs/images/settings.jpg" alt="The settings of the Beast crest in Nordic Mod Menu" width="500">](https://raw.githubusercontent.com/TheNordicOne/Silksong.RebalancedCrests/main/docs/images/settings.jpg)

*Rebalanced Crests in Nordic Mod Menu, a separate mod*

- One page for every crest
- Change settings while you play with F4
- Only shows the settings that matter for what you turned on

## Description

This mod is based on Holland's [Crest Reworks Series](https://www.youtube.com/playlist?list=PLOkGZTjTZ_Mlh9yaNjvVGT2tbgU-b32Kc) and is approved by him. We had a great time discussing further changes that go beyond what was discussed in the videos.

It implements all the proposed changes as best as possible, while keeping everything configurable.

- **All crests:** dash, glide and double jump right after attacking
- **Hunter:** faster pogo and run-slash, no Needle Strike pushback, upgraded crest keeps some focus when hit
- **Reaper:** up-slash in front, faster run-slash, bigger Needle Strike, instant pogo, better Silk Steal, new Harvest Bind, second silk skill slot
- **Wanderer:** faster run-slash, and two reworks to pick from: Critical Strike harp with a single-swipe Needle Strike, or a harp that turns the multi-hit Needle Strike into a critical swipe
- **Beast:** faster run-slash, faster and steeper pogo, a Needle Strike that hits twice, more forgiving fury, a blue tool slot
- **Architect:** optional faster pogo (off by default)

## Main features

Click a crest to see what changes. These are the default settings, and you can change or turn off each of them.

<details>
<summary><b>All crests</b></summary>

| Move | What changes | Vanilla |
|---|---|---|
| All attacks | You can dash, glide (Drifter's Cloak) and double jump during and right after an attack | Blocked for a moment after attacking |

</details>

<details>
<summary><b>Hunter</b></summary>

| Move | What changes | Vanilla |
|---|---|---|
| Run-slash | Hits right away | Short windup |
| Down-slash (pogo) | Hits right away | Short windup |
| Needle Strike | Does not push Hornet back | Pushes her back |
| Focus (upgraded crest) | Getting hit costs 6 focus | Getting hit costs all focus |

</details>

<details>
<summary><b>Reaper</b></summary>

| Move | What changes | Vanilla |
|---|---|---|
| Run-slash | Hits right away | Short windup |
| Up-slash | Hits in front of Hornet | Hits mostly behind her |
| Down-slash (pogo) | Hits right away and you keep control of Hornet. It is still a slow attack | Short windup, then pulls her diagonally down without control |
| Needle Strike | 25 % bigger | Normal size |
| Silk Steal | Every hit drops 2 Silk fragments | Random, 1 to 3 |
| Silk Steal | A Needle Strike drops 6 Silk fragments | Same as other hits |
| Silk Steal | Getting hit does not end it | Getting hit ends it |
| Silk Steal | Glow blinks before it ends | Glow stays until the end |
| Harvest Bind (new) | Up + Bind starts Silk Steal for 4 Silk, without healing | Up + Bind is a normal bind |
| Tools | The Up slot holds a second silk skill, used with Up + skill | Red tool slot |
| Tools | The Up slot needs the Memory Locket, the Down slot is free | The Down slot needs the locket |

- 3 Silk fragments are 1 Silk. Enemies that always drop 1 fragment still do.
- Silk Steal lasts 10 seconds like in vanilla, but you can change that.
- Harvest Bind is a quick bind like Architect's Craft Bind. Warding Bell and Injector Band work with it.
- If you already used a Memory Locket on the Down slot, it unlocks the Up slot instead.

</details>

<details>
<summary><b>Wanderer</b></summary>

| Move | What changes | Vanilla |
|---|---|---|
| Run-slash | Hits right away | Short windup |
| Critical hits | Nail hits fill a harp. When it is full, the next Needle Strike is critical (3× damage) | 2 % chance per nail hit with 9 or more Silk |
| Needle Strike | Depends on the rework you pick | Many quick hits |

**Reworks**

| Rework | Needle Strike |
|---|---|
| Critical Strike (default) | Always one powerful swipe. It is critical when the harp is full |
| Harp Needle Strike | Many quick hits like in vanilla. When the harp is full, the next one is a critical swipe instead |
| Vanilla | No harp. Needle Strike and critical hits like in vanilla |

- It takes 7 hits to fill the harp.
- With Harp Needle Strike, a Needle Strike that hits also fills the harp a bit, and every second hit of it gives Silk (up to 3 per enemy). The critical swipe gives 1 Silk.

</details>

<details>
<summary><b>Beast</b></summary>

| Move | What changes | Vanilla |
|---|---|---|
| Run-slash | Hits right away | Short leap before the hit |
| Down-slash (pogo) | Starts right away | Short windup |
| Down-slash (pogo) | Goes down at 45°, like Hunter's | Goes forward, then curves down |
| Needle Strike | Swings twice and can hit twice, with 75 % damage each | Leaps forward and hits once |
| Fury | Always lasts 6 seconds | 5 seconds, shorter when you get hit, longer when you hit |
| Fury | A kill heals all masks fury still allows (up to 3 in total) | 1 mask per hit |
| Fury | A Needle Strike heals 2 masks | 1 mask |
| Fury | Glow blinks and heartbeat gets louder before it ends | Glow stays until the end |
| Tools | A blue slot replaces the left yellow one | No blue slot |

**Needle Strike styles**

| Style | What it does |
|---|---|
| Strike Once In Place | Swings as soon as you release, without the leap |
| Swing Twice | Swings up, leaps, swings down. Hits an enemy once |
| Strike Twice (default) | Same swings, but both can hit |

For the last two, you can choose what Hornet does after each swing that hits: bounce back, stop, or chase the enemy.

The blue slot can also be a new one above the Up slot, so you keep both yellow slots.

</details>

<details>
<summary><b>Architect</b></summary>

| Move | What changes | Vanilla |
|---|---|---|
| Down-slash (pogo) | Hits as soon as you release attack. Holding still charges it. **Off by default** | Short windup |

</details>

## Installation instructions

The easiest way is to install it from Thunderstore with a mod manager like r2modman or Gale.

For a manual install you will need to have the BepInEx mod loader installed. Check out
the [installation instructions on the official website](https://docs.bepinex.dev/articles/user_guide/installation/index.html).
Once you got it installed, download this mod and look into the zip:

- If it has a folder called `BepInEx`, unpack the zip into `Hollow Knight Silksong`.
- If it has a folder called `plugins`, copy what is inside that folder into `Hollow Knight Silksong/BepInEx/plugins/RebalancedCrests`.

## Settings

Every change can be turned off and tuned individually. Every crest has its own section, and settings are named `<Move> - <Change>`, so everything about one move sits together.

| Where | How |
|---|---|
| [Nordic Mod Menu](https://thunderstore.io/c/hollow-knight-silksong/p/NordicMods/NordicModMenu/) (recommended) | Choose **Mods** in the main menu or the pause menu, or press F4 while playing |
| [ModMenu](https://thunderstore.io/c/hollow-knight-silksong/p/silksong_modding/ModMenu/) | Works too, but it is one long list that does not show which crest a setting belongs to |
| A BepInEx configuration manager | Press F1 |
| Without any menu | Edit `BepInEx/config/com.thenordicone.rebalancedcrests.cfg` |

Two settings under `General` are for the whole mod:

- `Mod - Enable tweaks` turns all changes on or off at once.
- `Mod - Preset` sets everything to the recommended values with `Default`. Changing any setting switches to `Custom`, and switching back to `Custom` restores your own values.

## Requirements

Only BepInEx. A mod manager installs it automatically.

## Artwork

The icon for this mod was created by @acheofslowdecay.
