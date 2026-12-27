# Description

HoldToDeconstruct lets you remove building pieces one after another without clicking for each piece.
Hold the Deconstruct button, and the mod repeats the game's own removal on the next piece under your
crosshair.

A normal click still removes one piece on release, as in vanilla. A short press is not changed.

# Demo

https://youtu.be/sxsGafOI2YE

## How the repeat works

- The repeat starts after you hold the Deconstruct button for `RepeatDelay` seconds (default
  `0.25`).
- When `RequireCursorMovement` is on (default), move the crosshair to the next piece to continue.
  The crosshair must move at least `CursorMoveThreshold` degrees (default `3`).
- When `RequireExtraKey` is on (default off), hold the extra key together with the Deconstruct
  button. Only a hold with both keys repeats.
- When the hold has removed pieces, the release does not remove one more piece.

## Extra key

The extra key must not be the game's Alt place key (copy piece), because the game copies the piece
instead of removing it. In vanilla, Alt place is `Left Shift`. The mod writes a warning in the log
when the extra key is the Alt place key.

The extra key is read directly from the keyboard. You can walk while you hold it.

# Installation

This mod is client-side only.

## Using a mod manager (recommended)

You can install the mod using Vortex or Gale.

## Manual

Install BepInExPack for Valheim. Copy the DLL file to
`Steam\steamapps\common\Valheim\BepInEx\plugins\`

# Configuration

The settings are in `BepInEx/config/orax.HoldToDeconstruct.cfg`.

- `Enable`: turn the mod on or off. When it is off, you press the Deconstruct button for each piece.
  Default: `true`.
- `RepeatDelay`: seconds between two removals. The Deconstruct button must also be held this long
  before the mod starts to repeat. From `0.05` to `3`. Default: `0.25`.
- `RequireCursorMovement`: repeat only after the crosshair moves. Default: `true`.
- `CursorMoveThreshold`: crosshair movement needed before the next removal, in degrees. From `0.1`
  to `45`. Default: `3`.
- `RequireExtraKey`: hold the extra key together with the Deconstruct button to remove more than one
  piece. Default: `false`.
- `ExtraKey`: the extra key to hold, written as a `KeyCode` name, for example `LeftAlt` or
  `Keypad4`. One key only. Default: `LeftAlt`.
- `Debug`: write the key state to the log while the Deconstruct button is held. Use it to find out
  why a key does not work. Default: `false`.

# Misc.

My Valheim mods: [Nexus Mods](https://www.nexusmods.com/profile/0R4X/mods?gameId=3667) |
[Thunderstore](https://thunderstore.io/c/valheim/p/orax/) |
[Hexium](https://valheim.hexium.gg/?q=orax)

Source code: https://github.com/orax-Valheim-mods/

[![ko-fi](https://ko-fi.com/img/githubbutton_sm.svg)](https://ko-fi.com/S6S1LBNIQ)
