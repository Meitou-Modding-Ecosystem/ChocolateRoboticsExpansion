# Loading screens

The mod adds pictures to the Meitou loading screen, each 1920 x 1080, DXT1, no mipmaps, in `items/gui/`:

- `loading_screen_cre_crab.dds`: a crab walker in a storm at sea.
- `loading_screen_cre_giant.dds`: a scavenger meets a fallen giant robot in a ruined factory.


- Meitou 0.55.0 and newer show every `loading_screen*.dds` of an enabled mod beside the game's own, while the Interface setting "Mod loading
  screens" is on its Meitou side (the default). Older games, and the Faithful loading screen, ignore the files.
- It is optional: the Mods page shows a "Loading screens" switch under Chocolate Robotics Expansion that leaves its pictures out.
- A new picture goes in `items/gui/` under its own `loading_screen_cre_*.dds` name (never a numbered one, which would replace a game picture);
  `LoadingScreenTests` checks the name, format and 16:9 size.
