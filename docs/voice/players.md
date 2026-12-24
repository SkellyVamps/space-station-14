# Voice chat: player guide

Voice chat is part of the game; you play from the normal launcher. People hear you the way their character would: from
where your character is standing, quieter with distance, muffled through doors, not at all through walls or vacuum.

## Setting up your microphone

The game itself doesn't use your microphone: your browser does (or, if you prefer, the Chatter Box app).

1. Open **Options -> Voice** and press **Use browser microphone**. This server's voice page opens in your browser,
   already linked to you. Allow the microphone there, then leave the tab open (minimising it is fine).
2. Back in the game, press **Test microphone** and talk: you hear yourself exactly as others will, including your
   character's voice. Nobody else hears it. Press it again to stop.
3. Pick a different microphone, or mute, on the voice page itself.

Everything else stays the same: talk with your push to talk keys **in the game**, and the game decides who hears you.

* **Prefer an app to a browser tab?** The voice page has **The Chatter Box** app for download. Install it, then press
  **Open in the app** on the voice page, or **Copy link for the app** in Options -> Voice and paste it into the app.
  It reconnects by itself and asks before connecting to a server you haven't used before.
* **Copy link for the app** copies your personal link for the Chatter Box app (or another device). Don't share it:
  anyone with it can talk as you until you leave the server.
* Closing the tab or app stops your voice until you open it again.
* The console command `voicelink` does the same (`voicelink open`, `copy`, `print`, `off`).

## Talking

* **Push to talk** (default): hold **N** to talk to people nearby, **M** to talk over your headset radio.
  Change keys in **Options -> Controls** ("Voice: push to talk").
* **Voice activation**: switch *Mode* in Options -> Voice. You transmit whenever you're louder than the threshold.
  Raise the threshold if background noise keeps triggering it.
* While you type in chat or any text box, push to talk is ignored.
* A small **level meter** (three bars that move with their voice) appears above anyone talking, yourself included.
  It's white for normal talking, blue for a whisper, orange for a shout, the channel's colour when you talk on the
  radio or an intercom plays someone, and red when you try to talk but can't be heard. It only shows for people you
  can actually see: someone talking behind a wall or inside a locker is heard, but not marked.

### Whisper, talk, shout

The bar at the top of Headset channels picks **Whisper** (only the people right next to you), **Talk** or **Shout**
(across a room). While whispering, a blue circle around you shows how far you're heard; switching shows the new range
for a moment (Options -> Voice can turn the circle off). Walls and doors still muffle you. You can also bind a key to it in
Options -> Controls ("Voice: switch whisper / talk / shout"). It changes how far your voice carries in person,
including while you talk on a radio; the radio itself always sends your voice at the same level.

### Muting your microphone

The **Mic on** button next to it mutes your microphone: it turns red and says **Muted**, and nothing is sent whatever
key you press (bindable as "Voice: mute / unmute microphone"). If an **admin** has muted you, the button flashes
**red and purple**; hover it to see for how long.

Talking into a headset, intercom or handheld radio is still talking: people near you hear it at your whisper / talk /
shout setting, just as loud as normal speech.

### More radio keys

Options -> Voice -> *Extra radio keys* gives you up to three more radio keys, each set to its own channel (for
example key 2 = Security, key 3 = Engineering). Bind them in Options -> Controls ("Voice: push to talk (radio key 2)"
and so on). A key set to a channel your character doesn't have just talks normally.

## Intercoms and handheld radios

* An intercom or handheld radio with its **speaker** on plays its channel out loud. Everyone nearby hears it from the
  device, through walls and doors like normal speech, with the radio sound, whether or not they have a headset, and
  even if they turned that channel off in Headset channels (that only silences their own headset).
  The intercom you're talking into doesn't play your own voice back.
* To talk over an **intercom**, open it and **hold the "Hold to talk" button**. While it's held your voice goes out on
  the intercom's channel; no push to talk key needed. People around you still hear you as usual. Letting go,
  closing the window or walking away stops it. (The intercom's Mic. switch is for text chat only.)
* **Use a handheld radio** (Z in hand, or E on it) to open its menu:
  * **Frequency** (144.1 to 148.9): handheld radios only hear handheld radios on the same frequency, for text and
    voice. Pick one with your team.
  * **Microphone**: while on, it broadcasts what people say near it, just like text chat.
  * **Speaker** and **volume**: above 20% its speaker is heard around it like someone talking; at 20% or less only
    right next to it, like a whisper.
  * **Talk key** (default `\`, rebind it right there): hold it while you hold or wear the radio to talk into it,
    whatever the microphone switch says. People around you hear you too, at your whisper / talk / shout setting.

## Headset channels (PDA program)

Every PDA has a **Headset channels** program, and **the headset you wear** opens the same menu in its own window:
put the mouse over it in its ear slot and press the activate key (E). Using a headset in your hand (Z, or E on the hand)
puts it on instead, swapping it with the one you wear. The console command `voicechannels` opens the menu too.

It has two sides, **Primary channel** on the left and **Secondary channel** on the right:

* Each side has its own **push to talk key**, shown next to its title: the radio key for the primary channel, radio
  key 2 for the secondary one. **Click the key and press a new one** to rebind it right there (Escape cancels); it's
  saved like the controls menu.
* Under the title is the channel that key talks on. Click a channel in that side's list to pick it. **✖** goes back to
  your headset's default channel (primary) or clears it (secondary).
* The four **headphone buttons** choose which ear hears that channel: left, both, right, or off. For example primary
  in your left ear and secondary in your right, so you can tell them apart.
* The **bar between the two sides** is each channel's volume (the mark is normal; drag up for louder).
* The list shows the channels you can pick, all together with no headings: your departments' **voice channels**,
  every one with a **job icon** at the start and a strip in the department's colour, and **how many people are in
  each** on the right. A department's whole radio channel (Security, Command...) isn't in the list; it's your
  primary channel until you pick another, and **✖** goes back to it. Radio channels without voice channels
  (Syndicate, CentCom, a handheld radio) are listed themselves.
* **Voice channels** are extra channels inside each department's radio channel, only for voice:
  * every department has a **Coordination** channel and numbered team channels (Security has **Sec-Tactical-1 to 4**,
    everyone with a headset has **Common-1 to 4**, Command has **Bridge** and **Command-1/2**);
  * a channel's icon is its group's main job (the captain's star for Command, the security officer for Security,
    the passenger for Common...); channels for **jobs that work together** show that job's icon instead:
    Sec-Investigation (Detective), Atmospherics, Paramedics, Chemistry, Salvage and Kitchen. Only those jobs and
    the head of the department can use them. **Sec-Command** is only for the Head of Security and the Warden.
  * You need a headset that can talk on the department's channel (and the job, for a job channel). You hear a voice
    channel while it's your **primary or secondary channel**, so pick one on each side to follow two at once. The
    number next to it is how many people have it picked.
* Like text chat, every channel needs its **telecommunications server**: on a map without a working server (on the
  arrivals shuttle, or with the server unpowered or broken) the channel is **greyed out** and shows a **broken chain**
  instead of the number. Nobody hears you on it until it's back.
* At the top: **whisper / talk / shout** and your **microphone mute**.

The console command `voiceradio <channel>` also picks the primary channel.

## Who's talking

A small **Voice** panel shows a card for everyone you hear talking: people nearby, the radio, intercoms, and yourself
at the bottom. Each card has their name, how you hear them (radio channel, "(speaker)" for an intercom, whisper or
shout) in its colour, and a moving waveform of their voice. Cards stay a moment after someone stops, then fade.
People nearby are only named if you can see them; otherwise they show as **Unknown**.

* **F4** shows or hides it (change the key in Options -> Controls, "Voice: show/hide voice panel").
* **Drag** it anywhere on the screen; it stays where you put it. Options -> Voice can also hide it or reset its
  position.

## Animals and other creatures that can't talk

If your character can't speak (a hamster, mouse, dog, monkey, zombie...), nobody hears your microphone. When you talk,
your character makes its usual noise every second or so instead. Whatever can't be understood in text chat ("Squeak!")
can't be understood in voice either. You still hear everyone else normally, and a creature made sentient regains
its voice.

## Your character's voice

In the character editor, **Voice chat character voice** changes how *this character* sounds: pitch, vocal size,
brightness, roughness, breathiness, nasality and tremble. Press **Preview** to hear it with your microphone. Each
character keeps their own voice. Species add their own touch (a lizard's slight hiss, a Vox's sharpness...).

* **Preset** starts from a ready-made voice (deep, gravelly, soft, squeaky, nasal, elderly...); adjust from there.
* **Copy from** copies the voice of another of your characters.
* **Copy code** / **Paste code** turn a voice into a short piece of text (`VOICE1:...`) you can paste into another
  character or send to a friend.

In game, how you sound also depends on:

* **Your species**: lizards hiss a little, moths flutter, Vox are sharp, Vulpkanin growl slightly, Gingerbread are
  light and crumbly, and so on. Humans are the baseline.
* **What's over your mouth**: gas and breath masks, surgical masks and gaiters, hard face masks (animal masks, Joy),
  the plague doctor's beak, sealed helmets, muzzles. A clown mask makes you a bit nasal. Pulling a mask down removes
  the effect.
* **How you're doing**: drunk (slurred), drowsy, shaking, out of breath, suffocating or freezing (shivering) all
  change your voice while they last.
* Some devices can disguise your voice.

## Voice-to-text

If the server has it on (Options -> Voice tells you), what you say over voice chat is converted to text for the
server's admin logs, the same way text chat is logged. Only the text is kept; your audio is never recorded.

## Muting people

Right click someone -> **Voice** -> **Mute voice**, or pick a volume (50%-200%). This follows the *player*, not just
the body, for as long as the server keeps running. Options -> Voice has overall voice and radio volume, and a switch to turn voice chat
off completely.

## Troubleshooting

| Problem | Try |
|---|---|
| "No microphone could be opened" | Check it's plugged in and selected. On Windows/macOS, allow the game (or the SS14 launcher) to use the microphone in the system privacy settings. Close other apps holding it exclusively. |
| Others can't hear me | Use *Test microphone*. Check the level meter moves. Make sure you're not in vacuum, behind a wall, or muted (Options -> Voice shows if an admin muted you). Dead characters can't talk. |
| I'm too quiet / clipping | Adjust *Microphone volume*. |
| Background noise gets through | Turn up *Noise suppression*, raise *Noise gate* or the voice activation threshold, or use push to talk. |
| Hard to hear people over the game | Turn up *Lower game sounds while someone talks*. |
| Choppy voices | Raise *Network buffer*. |
| Echo | Use headphones. |
| Voice chat unavailable | The server may have voice disabled. |
