# Sounds: where they come from

Changed 2026-12-24: the casino sounds are now cut from real recordings. Same names and format as before.

The folders `_src`, `_calculated`, `assets/_sources` and `artifacts` named below are working folders and not on GitHub.

## Credits the game must show (CC BY 4.0)
These three need their author named where the player can see it. The lines below are enough as they stand.

- Roulette wheel sound by YleArkisto (cut and noise-reduced), CC BY 4.0 https://creativecommons.org/licenses/by/4.0/ , https://freesound.org/people/YleArkisto/sounds/280200/
- 1970s slot machine sound by YleArkisto (cut and noise-reduced), CC BY 4.0 https://creativecommons.org/licenses/by/4.0/ , https://freesound.org/people/YleArkisto/sounds/316887/
- Antique slot machine lever sound by designerschoice (cut and noise-reduced), CC BY 4.0 https://creativecommons.org/licenses/by/4.0/ , https://freesound.org/people/designerschoice/sounds/808161/

The source titles are in the table below. They are not for the game's screen: one of them names a slot brand.

## Format
- `.ogg` Vorbis, 44.1 kHz. One-shots are **mono** (the engine places them), loops and music are **stereo**.
- One-shots: each is about as loud as the calculated sound it replaces (K-weighted, loudest short window), so the game's
  volumes still fit. Peaks are therefore -3 dB **or lower**.
- amb_crowd, amb_slots, amb_bar: same integrated loudness as before (-18.6, -19.8, -19.6 LUFS). amb_crowd and amb_bar
  peak under -3 dB because of that.
- Loops and music join end to start: play them round with no crossfade and no gap.
- Extra takes are `name_2`, `name_3` and so on. The footsteps are `_1` to `_6`. A take only plays if a script picks it.

## Build again
    cd assets/audio/_src
    "<Soundscape>\.venv\Scripts\python" make_real.py              (or one group: roulette chips cards dice slots money footsteps floor bar rest)
It reads `assets/_sources` (the downloads), `../_calculated` (to match loudness) and the Soundscape folder (read only).

**Careful:** the older `make_sfx.py` and `make_loops.py` write the calculated sounds over the real ones.
After running either of them, run `make_real.py` again. `make_music.py` is not affected.

The sounds as they were before are in `_calculated/` (with `SHA256.txt` and the old notes, `SOURCES_calculated.md`).

## Each sound
| Sound | Now | Source | What was taken |
| --- | --- | --- | --- |
| roulette_spin | real | [280200](https://freesound.org/people/YleArkisto/sounds/280200/) | one real roll on a real wheel, faded out under the drop |
| roulette_drop, roulette_drop_2 | real | [280200](https://freesound.org/people/YleArkisto/sounds/280200/) | two real drops: ball off the track, deflector, frets, rest |
| chip_place, _2, _3, _4 | real | Kenney, Casino Audio (CC0) | chip-lay-1..3, chips-collide-2 |
| chip_stack, _2, _3 | real | Kenney, Casino Audio (CC0) | chips-handle-6, chips-handle-1, four chips-stack takes in a row |
| chip_slide | real | [532861](https://freesound.org/people/Joma86/sounds/532861/) | chips pushed across a table |
| card_deal, _2, _3, _4 | real | Kenney, Casino Audio (CC0) | card-slide-6, 5, 4, 1 |
| card_flip, _2, _3, _4 | real | Kenney, Casino Audio (CC0) | card-place-1..4 |
| card_shuffle, card_shuffle_2 | real | [734631](https://freesound.org/people/Vrymaa/sounds/734631/) | two riffle shuffles of a real deck |
| dice_shake, _2, _3 | real | Kenney, Casino Audio (CC0) | dice-shake-2, 1, 3 |
| dice_roll, _2, _3 | real | Kenney, Casino Audio (CC0) | dice-throw-3, dice-throw-1, die-throw-2 + 3 |
| slot_start, _2, _3 | real | [808161](https://freesound.org/people/designerschoice/sounds/808161/) | three pulls of an antique machine's lever |
| slot_stop, slot_stop_2 | real | [316887](https://freesound.org/people/YleArkisto/sounds/316887/) | two reels stopping on a 1970s one-armed bandit |
| slot_stop_3 | real | [808161](https://freesound.org/people/designerschoice/sounds/808161/) | one clunk of the antique lever |
| coin_burst, coin_burst_2 | real | [177985](https://freesound.org/people/LampEight/sounds/177985/) | single real coins, rebuilt into a pour |
| slot_win_small, slot_win_big | real + old tune | [177985](https://freesound.org/people/LampEight/sounds/177985/) | the same tunes as before (calculated); the coins in them are now real |
| jackpot | real + old tune | [177985](https://freesound.org/people/LampEight/sounds/177985/), [484513](https://freesound.org/people/neilraouf/sounds/484513/) | the same fanfare as before (calculated); coins and applause are now real |
| footstep_marble_1..6 | real | [878006](https://freesound.org/people/StarSoundzzz/sounds/878006/) | six single steps on marble |
| footstep_carpet_1..6 | real | [234855](https://freesound.org/people/mlsulli/sounds/234855/) | six single steps on carpet, top softened |
| wheel_tick, _2, _3, _4 | real | [274007](https://freesound.org/people/tony_bear/sounds/274007/) | four single peg clicks of a real prize wheel |
| register | real | [584168](https://freesound.org/people/clubmydia+/sounds/584168/) | keys, bell and drawer of an old cash register |
| door | real | [402464](https://freesound.org/people/LampEight/sounds/402464/) | a heavy wooden door: latch and creak, then it shuts |
| sword_hit | real | [364531](https://freesound.org/people/Christopherderp/sounds/364531/) | one sword hit |
| alarm | real | [882928](https://freesound.org/people/Qvantor/sounds/882928/) | an electric bell (no script plays this sound yet) |
| potion | real | [882264](https://freesound.org/people/Qvantor/sounds/882264/), [654242](https://freesound.org/people/njjjjjjjjjjjjjjjjjjjjjjjj/sounds/654242/) | a cork, then a gulp |
| potion_2 | real | [882264](https://freesound.org/people/Qvantor/sounds/882264/), [35052](https://freesound.org/people/Heigh-hoo/sounds/35052/), [654244](https://freesound.org/people/njjjjjjjjjjjjjjjjjjjjjjjj/sounds/654244/) | a cork, a pour, ice |
| amb_crowd (80 s) | real | [277444](https://freesound.org/people/mhtaylor67/sounds/277444/), Kenney, Casino Audio (CC0) | a real casino floor in Phoenix, shouts turned down; chips at far tables |
| amb_slots (92 s) | real | [499767](https://freesound.org/people/felix.blume/sounds/499767/), [259719](https://freesound.org/people/martialway47/sounds/259719/) | a real small casino in Chile, with a Las Vegas floor behind it |
| amb_bar (68 s) | real | com-crowd-restaurant (public domain, as before), [325194](https://freesound.org/people/EpicWizard/sounds/325194/), [654244](https://freesound.org/people/njjjjjjjjjjjjjjjjjjjjjjjj/sounds/654244/), [563285](https://freesound.org/people/syntheffects/sounds/563285/), [35052](https://freesound.org/people/Heigh-hoo/sounds/35052/), [501235](https://freesound.org/people/shelbyshark/sounds/501235/), [319994](https://freesound.org/people/KenRT/sounds/319994/), [385942](https://freesound.org/people/DrDufus/sounds/385942/) | the same real restaurant talk as before; glasses, ice, pouring and set-downs are new |

Still calculated, unchanged: ball_draw, blip, button, button_back, win_small, win_big, lose (screen tones and own
melodies), amb_dungeon and amb_cantina (made-up places), music_lounge, music_menu, music_owner.

## The downloads
Fetched 2026-12-24 without an account. Each has its own folder under `assets/_sources/` with a `SOURCES.md`
(file link, size, licence). The freesound files are the site's high quality previews (lossy), not the originals.

- Kenney, Casino Audio, CC0: https://opengameart.org/content/54-casino-sound-effects-cards-dice-chips
  (`oga_kenney_casino_audio/`)

| freesound | Name | Author | Licence |
| --- | --- | --- | --- |
| [35052](https://freesound.org/people/Heigh-hoo/sounds/35052/) | pouring_whisky.aif by Heigh-hoo | Heigh-hoo | CC0 1.0 |
| [177985](https://freesound.org/people/LampEight/sounds/177985/) | SlotLoadedCoinTray.wav by LampEight | LampEight | CC0 1.0 |
| [234855](https://freesound.org/people/mlsulli/sounds/234855/) | Footsteps_Carpet.wav by mlsulli | mlsulli | CC0 1.0 |
| [259719](https://freesound.org/people/martialway47/sounds/259719/) | Casino - Las Vegas Slot Machines by martialway47 | martialway47 | CC0 1.0 |
| [274007](https://freesound.org/people/tony_bear/sounds/274007/) | prize wheel by tony_bear | tony_bear | CC0 1.0 |
| [277444](https://freesound.org/people/mhtaylor67/sounds/277444/) | Casino Floor, Phoenix AZ (Audio Field Recording) [mono] by mhtaylor67 | mhtaylor67 | CC0 1.0 |
| [280200](https://freesound.org/people/YleArkisto/sounds/280200/) | Ruletti / Roulette, a few rolls, close sound by YleArkisto | YleArkisto | CC BY 4.0 |
| [316887](https://freesound.org/people/YleArkisto/sounds/316887/) | Peliautomaatti, Yksikätinen rosvo / Old slot machine, game, mechanical One armed bandit from the 1970s (Aristocrat Olympia), playing sounds, big win, jackpot, jingle, coins fall into a metal cup, coins tinkle by YleArkisto | YleArkisto | CC BY 4.0 |
| [319994](https://freesound.org/people/KenRT/sounds/319994/) | Cocktail Sounds.wav by KenRT | KenRT | CC0 1.0 |
| [325194](https://freesound.org/people/EpicWizard/sounds/325194/) | Wine Glasses on contact (Clink) by EpicWizard | EpicWizard | CC0 1.0 |
| [364531](https://freesound.org/people/Christopherderp/sounds/364531/) | Swords Clash - High Quality #3 by Christopherderp | Christopherderp | CC0 1.0 |
| [385942](https://freesound.org/people/DrDufus/sounds/385942/) | Shot glass sounds.wav by DrDufus | DrDufus | CC0 1.0 |
| [402464](https://freesound.org/people/LampEight/sounds/402464/) | Door Open Close Heavy Wooden Medium Creak Seal Theatre by LampEight | LampEight | CC0 1.0 |
| [484513](https://freesound.org/people/neilraouf/sounds/484513/) | small group applauding (48/24) by neilraouf | neilraouf | CC0 1.0 |
| [499767](https://freesound.org/people/felix.blume/sounds/499767/) | Slot machine in a small casino (Chile) by felix.blume | felix.blume | CC0 1.0 |
| [501235](https://freesound.org/people/shelbyshark/sounds/501235/) | Dropping Ice Into Glass Then Pouring Water.wav by shelbyshark | shelbyshark | CC0 1.0 |
| [532861](https://freesound.org/people/Joma86/sounds/532861/) | AllInPushChips.wav by Joma86 | Joma86 | CC0 1.0 |
| [563285](https://freesound.org/people/syntheffects/sounds/563285/) | Ice cubes in a cocktail glass or pitcher by syntheffects | syntheffects | CC0 1.0 |
| [584168](https://freesound.org/people/clubmydia+/sounds/584168/) | old cash register open and close with a bing by clubmydia+ | clubmydia+ | CC0 1.0 |
| [654242](https://freesound.org/people/njjjjjjjjjjjjjjjjjjjjjjjj/sounds/654242/) | Taking a drink.wav by njjjjjjjjjjjjjjjjjjjjjjjj | njjjjjjjjjjjjjjjjjjjjjjjj | CC0 1.0 |
| [654244](https://freesound.org/people/njjjjjjjjjjjjjjjjjjjjjjjj/sounds/654244/) | Ice clinking in glass.wav by njjjjjjjjjjjjjjjjjjjjjjjj | njjjjjjjjjjjjjjjjjjjjjjjj | CC0 1.0 |
| [734631](https://freesound.org/people/Vrymaa/sounds/734631/) | Playing cards - Shuffling deck & deal by Vrymaa | Vrymaa | CC0 1.0 |
| [808161](https://freesound.org/people/designerschoice/sounds/808161/) | GAMECas-Blue Snowball Microphone, CU_Slot Machine, Antique, Lever Pulls_Nicholas Judy_TDC by designerschoice | designerschoice | CC BY 4.0 |
| [878006](https://freesound.org/people/StarSoundzzz/sounds/878006/) | steps on marble by StarSoundzzz | StarSoundzzz | CC0 1.0 |
| [882264](https://freesound.org/people/Qvantor/sounds/882264/) | Cork Pop by Qvantor | Qvantor | CC0 1.0 |
| [882928](https://freesound.org/people/Qvantor/sounds/882928/) | School Bell Ringing by Qvantor | Qvantor | CC0 1.0 |

Fetched and looked at, but **not used** (may be deleted):
118985, 170709, 207200, 213922, 361346, 371017, 371018, 416389, 509534, 538522, 571577, 633997, 675867, 691376, 732573, 752284, 753290, 761118, 848210, 850378, 854521.

The calculated parts that remain (in the win tunes) use GeneralUser GS 2.0.3 by S. Christian Collins; see
`_calculated/SOURCES_calculated.md`.

## More takes, 2026-12-25 (guestfix)
Made by `artifacts/guestfix/sound/make_more.py` (cuts and beds), then `fix_quiet.py`, `tidy.py`, `tidy2.py`, `tidy3.py` (takes put right), `slots5.py`, `bars.py` (bar) and `make_music3.py` (music). No new download: everything comes from the recordings listed above or from others in `assets/_sources` (all CC0, except 280200 and 808161, CC BY 4.0, whose credits are above).
Used here for the first time, all CC0 1.0, page https://freesound.org/s/<number>/ , author and link in `assets/_sources/freesound_<number>/SOURCES.md`: 47185, 59194, 83915, 185986, 195907, 201808, 204486, 256508, 353975, 402466, 466141, 540368, 544602, 622150, 661686, 666776, 667567, 709624, 765064, 776098, 850377, 853599.
- chips, cards, dice: Kenney (CC0), 667567, 540368, 201808, 850377, 256508, 666776, 185986, 466141, 353975, 47185. Coins: 177985. Doors: 402464, 402466. Cash register: 83915, 584168. Sword: 364531 at three pitches. Potion: 622150, 654242, 654244. Footsteps: 544602, 853599. Slot parts: 808161 and pitched copies of the present stops.
- roulette: 280200, 59194, 709624.
- far_cheer 484513 and 277444, far_coins 177985, far_glass 325194, far_page and far_laugh from the GeneralUser GS sound font.
- beds: amb_crowd_2 to _4 765064, amb_crowd_5 195907, amb_slots_2 776098, _3 259719, _4 499767, _5 204486 over 776098. amb_bar_2 talk 661686, amb_bar_3 com-crowd-restaurant (public domain), glasses, ice and pouring as in amb_bar.
- win_small, win_big, lose, slot wins, buttons, blip, ball_draw: calculated like the first ones, other tunes.
- music_menu_2, _3, music_lounge_2, _3, music_owner_2, _3: own tunes, written note by note for this game (`make_music3.py`), played by the Soundscape engine with the GeneralUser GS sound font.
