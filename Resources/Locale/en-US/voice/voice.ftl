## Verbs

verb-categories-voice = Voice
voice-verb-mute = Mute voice
voice-verb-unmute = Unmute voice
voice-verb-volume = Voice volume { $percent }%
voice-verb-admin-mute = Voice mute (admin)
voice-verb-admin-unmute = Remove voice mute (admin)

## Commands

cmd-voicemute-desc = Prevents a player from using voice chat.
cmd-voicemute-help = Usage: voicemute <player> [minutes, 0 = indefinite] [reason...]
cmd-voicemute-invalid-minutes = Minutes must be a non-negative number.
cmd-voicemute-no-player = Unable to find a player named { $player }.
cmd-voicemute-success = { $player } is now voice muted.
cmd-voicemute-hint-player = <player>
cmd-voicemute-hint-minutes = [minutes]
cmd-voicemute-hint-reason = [reason]

cmd-voiceunmute-desc = Lifts a voice chat mute.
cmd-voiceunmute-help = Usage: voiceunmute <player>
cmd-voiceunmute-success = { $player } can use voice chat again.
cmd-voiceunmute-not-muted = { $player } is not voice muted.

cmd-voicemutes-desc = Lists players who are voice muted.
cmd-voicemutes-help = Usage: voicemutes
cmd-voicemutes-none = Nobody is voice muted.

cmd-voicestats-desc = Shows voice chat routing and performance statistics.
cmd-voicestats-help = Usage: voicestats

## Character editor

humanoid-profile-editor-character-voice-label = Voice chat character voice
humanoid-profile-editor-character-voice-pitch = Pitch
humanoid-profile-editor-character-voice-formant = Vocal size
humanoid-profile-editor-character-voice-brightness = Brightness
humanoid-profile-editor-character-voice-roughness = Roughness
humanoid-profile-editor-character-voice-breathiness = Breathiness
humanoid-profile-editor-character-voice-nasality = Nasality
humanoid-profile-editor-character-voice-tremble = Tremble
humanoid-profile-editor-character-voice-preset = Preset
humanoid-profile-editor-character-voice-preset-custom = Custom
humanoid-profile-editor-character-voice-copy-from = Copy from
humanoid-profile-editor-character-voice-copy-from-choose = Another character...
humanoid-profile-editor-character-voice-copy-code = Copy code
humanoid-profile-editor-character-voice-copy-code-tooltip = Copies this voice as text, to paste into another character or share with a friend.
humanoid-profile-editor-character-voice-paste-code = Paste code
humanoid-profile-editor-character-voice-paste-code-tooltip = Sets this character's voice from a code copied with "Copy code".
humanoid-profile-editor-character-voice-preview = Preview
humanoid-profile-editor-character-voice-preview-tooltip = Hear your microphone (the voice page in your browser, or the Chatter Box app) through this character's voice, including species. Nobody else hears it. Opens the voice page if it isn't connected yet.
humanoid-profile-editor-character-voice-randomize = Randomize
humanoid-profile-editor-character-voice-reset = Reset

## Voice impersonation

voice-impersonator-verb-record = Record voice
voice-impersonator-verb-record-message = Record this person's voice so the voice changer can imitate it.
voice-impersonator-recording = You start discreetly recording their voice...
voice-impersonator-recorded = Recorded { $name }'s voice. Set the voice changer's name to "{ $name }" to use it.
voice-impersonator-examine = It has voice recordings of: { $names }.

## Options

ui-options-tab-voice = Voice
ui-options-voice-header = Voice chat
ui-options-voice-enabled = Enable voice chat (speaking and hearing)
ui-options-voice-transcribe-notice = This server converts voice chat to text for its admin logs, like text chat is logged. Your audio itself is not recorded.
ui-options-voice-level = Input level
ui-options-voice-mic-test = Test microphone
ui-options-voice-mic-test-tooltip = Hear yourself through your current character's voice. Nobody else hears it. Needs your browser or app microphone connected.
ui-options-voice-transmit-header = Transmission
ui-options-voice-input-mode = Mode
ui-options-voice-mode-ptt = Push to talk
ui-options-voice-mode-vad = Voice activation
ui-options-voice-ptt-hint = Push to talk: { $key }. Radio: { $radioKey }. Change these in Controls.
ui-options-voice-unbound = unbound
ui-options-voice-activation-threshold = Voice activation threshold
ui-options-voice-activation-release = Voice activation hold time
ui-options-voice-radio-keys-header = Extra radio keys
ui-options-voice-radio-keys-hint = Each key talks on its own channel. Bind them in Controls under "Voice".
ui-options-voice-radio-key2 = Radio key 2 channel
ui-options-voice-radio-key3 = Radio key 3 channel
ui-options-voice-radio-key4 = Radio key 4 channel
ui-options-voice-radio-key-unset = Not set
ui-options-voice-off = Off
ui-options-voice-output-header = Playback
ui-options-voice-output-volume = Voice volume
ui-options-voice-radio-volume = Radio voice volume
ui-options-voice-jitter-buffer = Network buffer (smoothness vs. delay)
ui-options-voice-ducking = Lower game sounds while someone talks
ui-options-voice-indicators = Show speaking indicators
ui-options-voice-range-circle = Show how far your voice reaches (a circle while whispering, or when you switch)
ui-options-voice-radio-panel = Show who's talking panel
ui-options-voice-radio-panel-reset = Reset who's talking panel position
ui-options-voice-mute-hint = To mute or change the volume of a specific player, right click them and use the Voice menu.

ui-options-voice-status-server-disabled = Voice chat is disabled on this server.
ui-options-voice-status-admin-muted = You have been muted from voice chat by an administrator.
ui-options-voice-status-no-microphone = No microphone connected yet: use your browser or the Chatter Box app below.
ui-options-voice-status-capturing = Your microphone: { $device }.
ui-options-voice-device-web = the voice page in your browser
ui-options-voice-device-app = the Chatter Box app

## Client commands

cmd-voiceradio-desc = Chooses the radio channel used by the radio push-to-talk key.
cmd-voiceradio-help = Usage: voiceradio [channel]. Without a channel, resets to your headset's default channel.
cmd-voiceradio-no-entity = You aren't controlling anything that can talk.
cmd-voiceradio-default = Radio push to talk uses your default channel ({ $channel }).
cmd-voiceradio-available = Available channels: { $channels }
cmd-voiceradio-unavailable = You can't transmit on { $channel }.
cmd-voiceradio-set = Radio push to talk now transmits on { $channel }.
cmd-voiceradio-hint = <channel>

## Who's talking panel

voice-radio-panel-title = Voice
voice-radio-panel-title-tooltip = Who is talking right now. Drag to move it; F4 hides it. Channels are in your PDA's Headset channels program, or press E on the headset you wear.
voice-radio-panel-volume-tooltip = Volume of { $channel } (middle is normal).

## Headset channels (PDA program and headset menu)

headset-channels-program-name = Headset channels
voice-channels-title = Headset channels
voice-channels-primary = Primary channel
voice-channels-secondary = Secondary channel
voice-channels-default = { $channel } (default)
voice-channels-none = None
voice-channels-clear-primary = Go back to your headset's default channel.
voice-channels-clear-secondary = Stop using a secondary channel.
voice-channels-no-radio = You have no radio. Put on a headset to talk on channels.
voice-channels-key-tooltip = The key you hold to talk on this channel. Click, then press a new key (Escape cancels).
voice-channels-key-press = Press a key...
voice-channels-key-unbound = Unbound
voice-channels-ear-left = Hear this channel in your left ear.
voice-channels-ear-both = Hear this channel in both ears.
voice-channels-ear-right = Hear this channel in your right ear.
voice-channels-ear-off = Don't hear voice on this channel.
voice-channels-row-tooltip = Click to talk on { $channel } with this side's key.
voice-channels-row-listen-only = You can hear { $channel } but not talk on it.
voice-channels-count-tooltip = People in this channel.
voice-channels-unreachable = Can't reach this channel's telecommunications server: nobody would hear you, and you won't hear anyone.



## Voice presets (character editor)

voice-preset-neutral = Neutral
voice-preset-deep = Deep
voice-preset-booming = Booming
voice-preset-gravelly = Gravelly
voice-preset-hoarse = Hoarse
voice-preset-soft = Soft
voice-preset-whispery = Whispery
voice-preset-bright = Bright
voice-preset-youthful = Youthful
voice-preset-squeaky = Squeaky
voice-preset-nasal = Nasal
voice-preset-nervous = Nervous
voice-preset-elderly = Elderly

## Voice panel: who is talking, whisper / talk / shout, mute

voice-panel-you = You
voice-panel-unknown = Unknown
voice-panel-route-radio = Radio
voice-panel-route-loudspeaker = { $channel } (speaker)
voice-panel-route-intercom = { $channel } (intercom)
voice-panel-route-muted = Muted
voice-panel-route-admin-muted = Muted by admin
voice-panel-route-cant-speak = Can't speak

voice-range-whisper = Whisper
voice-range-talk = Talk
voice-range-shout = Shout
voice-range-whisper-tooltip = Whisper: only people right next to you hear you.
voice-range-talk-tooltip = Talk: people around you hear you.
voice-range-shout-tooltip = Shout: heard across a room and beyond.

voice-panel-mute-off = Mic on
voice-panel-mute-off-tooltip = Your microphone is on. Click to mute it.
voice-panel-mute-on = Muted
voice-panel-mute-on-tooltip = You muted your microphone. Click to unmute it.
voice-panel-mute-admin = Muted
voice-panel-mute-admin-tooltip = An admin has muted your voice until they lift it.
voice-panel-mute-admin-tooltip-timed = An admin has muted your voice for { $minutes } more { $minutes ->
    [one] minute
   *[other] minutes
}.

## Voice webpage / app as the microphone

ui-options-voice-external-header = Microphone
ui-options-voice-external-status-off = Voice chat uses your web browser, or the Chatter Box app, as your microphone. Press Use browser microphone, or copy the link into the app.
ui-options-voice-external-status-not-in-game = Join a server with voice chat to connect your microphone.
ui-options-voice-external-status-web = Your microphone is the voice webpage in your browser. Keep it open; your push to talk keys still work as usual.
ui-options-voice-external-status-app = Your microphone is the Chatter Box app. Your push to talk keys still work as usual.
ui-options-voice-external-open = Use browser microphone
ui-options-voice-external-open-tooltip = Opens this server's voice page in your browser, already linked to you. Allow the microphone there.
ui-options-voice-external-copy = Copy link for the app
ui-options-voice-external-copy-tooltip = Copies your personal voice link. Paste it into the Chatter Box app, or open it on another device. Don't share it: it lets someone talk as you.
ui-options-voice-external-copied = Link copied
ui-options-voice-external-disconnect = Use game microphone

cmd-voicelink-desc = Uses the voice webpage or the Chatter Box app as your microphone.
cmd-voicelink-help = Usage: voicelink [open | copy | print | off]. open: open the voice page in your browser. copy: copy your link for the app. print: show your link. off: go back to the game's microphone.
cmd-voicelink-copied = Your voice link is on the clipboard. Don't share it: it lets someone talk as you.

cmd-voicechannels-desc = Opens the Headset channels menu: which radio channels you talk and listen on.
cmd-voicechannels-help = Usage: voicechannels

## Voice-only channels (Resources/Prototypes/Voice/voice_channels.yml)

voice-channel-common-1 = Common-1
voice-channel-common-2 = Common-2
voice-channel-common-3 = Common-3
voice-channel-common-4 = Common-4
voice-channel-bridge = Bridge
voice-channel-command-1 = Command-1
voice-channel-command-2 = Command-2
voice-channel-sec-command = Sec-Command
voice-channel-sec-coordination = Sec-Coordination
voice-channel-sec-investigation = Sec-Investigation
voice-channel-sec-tactical-1 = Sec-Tactical-1
voice-channel-sec-tactical-2 = Sec-Tactical-2
voice-channel-sec-tactical-3 = Sec-Tactical-3
voice-channel-sec-tactical-4 = Sec-Tactical-4
voice-channel-eng-coordination = Eng-Coordination
voice-channel-atmospherics = Atmospherics
voice-channel-eng-team-1 = Eng-Team-1
voice-channel-eng-team-2 = Eng-Team-2
voice-channel-med-coordination = Med-Coordination
voice-channel-paramedics = Paramedics
voice-channel-chemistry = Chemistry
voice-channel-med-team-1 = Med-Team-1
voice-channel-med-team-2 = Med-Team-2
voice-channel-sci-coordination = Sci-Coordination
voice-channel-sci-team-1 = Sci-Team-1
voice-channel-sci-team-2 = Sci-Team-2
voice-channel-cargo-coordination = Cargo-Coordination
voice-channel-salvage = Salvage
voice-channel-cargo-team-1 = Cargo-Team-1
voice-channel-cargo-team-2 = Cargo-Team-2
voice-channel-service-coordination = Service-Coordination
voice-channel-kitchen = Kitchen
voice-channel-service-team-1 = Service-Team-1
voice-channel-service-team-2 = Service-Team-2

## Handheld radio menu

voice-handheld-title = Handheld radio
voice-handheld-frequency = Frequency (MHz). Only handheld radios on the same frequency hear each other.
voice-handheld-mic-on = Microphone: on
voice-handheld-mic-off = Microphone: off
voice-handheld-mic-tooltip = While on, it picks up what's said near it, like text chat. The talk key works either way.
voice-handheld-speaker-on = Speaker: on
voice-handheld-speaker-off = Speaker: off
voice-handheld-volume = Volume
voice-handheld-volume-talk = { $percent }%: heard around it like someone talking.
voice-handheld-volume-whisper = { $percent }%: only heard right next to it, like a whisper.
voice-handheld-key = Talk key
voice-handheld-hint = Hold the talk key while you hold or wear the radio to talk into it. People around you hear you too, at your whisper / talk / shout setting.
