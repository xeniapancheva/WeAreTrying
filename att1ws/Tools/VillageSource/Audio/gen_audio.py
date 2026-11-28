"""Ashgrove audio via ElevenLabs. Key comes from ELEVENLABS_API_KEY (never printed).
python gen_audio.py <out_dir> sfx [ids...]      -> sound effects (2 takes each)
python gen_audio.py <out_dir> voice             -> Mira's lines (voice design previews, one long take, 3 variants)
"""
import os, sys, json, time, base64
import requests

OUT = sys.argv[1]; MODE = sys.argv[2]; ONLY = set(sys.argv[3:])
API = "https://api.elevenlabs.io"
KEY = os.environ["ELEVENLABS_API_KEY"]
H = {"xi-api-key": KEY}
os.makedirs(OUT, exist_ok=True)

SFX = [
    # id, prompt, seconds, loop, influence
    ("phone_ring", "Vintage 1950s rotary telephone bell ringing loudly in an empty wooden room: one long mechanical double ring, then silence. Real metal bells, slight room reverb.", 4.0, True, 0.6),
    ("line_static", "Old telephone receiver line noise: soft crackling static, low electrical hum and hiss, eerie and empty. No voices, no music.", 5.0, True, 0.5),
    ("tv_static_freeze", "Harsh analog TV static noise burst with stuttering digital glitches and a high electronic whine, sudden and loud. No voices.", 2.5, False, 0.6),
    ("bell_toll", "A single toll of a large old church bell far away in a foggy forest at night, long resonant decay, distant reverb.", 6.0, False, 0.6),
    ("drone_sting", "Low ominous horror drone swelling up with dissonant strings and a deep sub rumble, dark cinematic tension rise.", 3.5, False, 0.5),
    ("jumpscare_hit", "Horror movie jumpscare stinger: violent screeching dissonant string stab with a distorted metallic shriek and deep impact, sudden and very loud.", 2.0, False, 0.7),
    ("ghost_whispers", "Ghostly overlapping whispers of a little girl, breathy and unintelligible, slowly circling, echoing in the dark. Horror ambience, no music.", 6.0, True, 0.5),
    ("gate_creak", "An old wooden village gate with rusty iron hinges creaking open slowly at night.", 2.5, False, 0.6),
    ("shutter_slam", "A wooden window shutter slamming hard against a house wall in the wind, sharp loud bang with a short rattle.", 1.5, False, 0.7),
    ("night_ambience", "Night ambience in an abandoned rural village: cold wind through pine trees, distant owl, faint crickets, wooden houses creaking softly. Eerie and lonely. No music, no voices.", 22.0, True, 0.4),
    ("chase_music", "Intense horror chase music loop: pounding low taiko drums, racing heartbeat, screeching tremolo strings and metallic hits, panic and dread.", 16.0, True, 0.5),
    ("car_escape", "An old car engine coughing, then starting on the first try, revving, and driving away fast on a gravel road, tires crunching.", 6.0, False, 0.6),
    ("lamp_flicker", "An old electric lamp flickering: buzzing filament, sputtering electrical crackles, then going dark.", 2.0, False, 0.6),
    ("breathing_door", "Slow, heavy, wet breathing right behind a closed wooden door, unsettling and close. No words.", 4.0, False, 0.5),
]


def sfx(take_dir):
    spent = 0
    for sid, prompt, dur, loop, infl in SFX:
        if ONLY and sid not in ONLY: continue
        for t in (1, 2):
            path = os.path.join(take_dir, f"{sid}__t{t}.mp3")
            if os.path.exists(path): continue
            body = {"text": prompt, "duration_seconds": dur, "prompt_influence": infl, "loop": loop, "model_id": "eleven_text_to_sound_v2"}
            for attempt in range(4):
                r = requests.post(f"{API}/v1/sound-generation", params={"output_format": "mp3_44100_192"}, json=body, headers=H, timeout=240)
                if r.status_code == 200 and len(r.content) > 1000:
                    open(path, "wb").write(r.content)
                    cost = int(r.headers.get("character-cost", dur * 10)); spent += cost
                    print(f"ok {sid} t{t} cost={cost}"); break
                print(f"retry {sid} {r.status_code}: {r.text[:200]}"); time.sleep(3 + attempt * 3)
    print("spent", spent)


LINES = ("You came back.  ...  You always come back.  ...  He took my doll away. He locked it in the shed.  ...  "
         "Zero... four... one... three.  ...  Bring it back to me. To the well.  ...  Thank you.  ...  "
         "Now you can stay with me. Forever.")


def voice():
    descs = [
        "An adult woman whispering slowly in a hollow, breathy, haunting voice, sad and distant, as if speaking from deep under cold water.",
        "A soft-spoken adult woman with a fragile, airy whisper and long pauses, melancholic and eerie, slightly hollow and far away.",
    ]
    meta = []
    for di, desc in enumerate(descs):
        body = {"voice_description": desc, "text": LINES}
        r = requests.post(f"{API}/v1/text-to-voice/create-previews", json=body, headers=H, timeout=240)
        if r.status_code != 200:
            print("voice design failed", r.status_code, r.text[:300]); continue
        d = r.json()
        for pi, p in enumerate(d.get("previews", [])):
            path = os.path.join(OUT, f"mira_d{di}_p{pi}.mp3")
            open(path, "wb").write(base64.b64decode(p["audio_base_64"]))
            meta.append({"file": path, "desc": desc, "dur": p.get("duration_secs")})
            print("preview", path, p.get("duration_secs"))
    json.dump(meta, open(os.path.join(OUT, "voice_meta.json"), "w"), indent=1)


if MODE == "sfx":
    sfx(OUT)
elif MODE == "voice":
    voice()
