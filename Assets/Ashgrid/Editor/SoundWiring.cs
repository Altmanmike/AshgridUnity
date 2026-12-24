using UnityEditor;
using UnityEngine;

namespace Ashgrid.EditorTools
{
    /// <summary>Branche les sons générés (<see cref="SoundForge"/>) sur le héros, les monstres, les objets et l'ambiance.</summary>
    public static class SoundWiring
    {
        static AudioClip C(string name) => SoundForge.Clip(name);
        static AudioClip[] All(string name) => SoundForge.Clips(name);

        public static void EnsureSounds()
        {
            if (!SoundForge.Present) SoundForge.Generate();
            else SoundForge.GenerateMissing();
        }

        /// <summary>Pas : linoléum, carrelage, béton, tôle, flaque…</summary>
        public static void Steps(FootstepBank bank)
        {
            if (!bank) return;
            foreach (var e in bank.entries)
            {
                switch (e.surface)
                {
                    case SurfaceType.Linoleum: e.clips = All("step_lino"); e.volume = 0.55f; break;
                    case SurfaceType.Tile: e.clips = All("step_in"); e.volume = 0.6f; break;
                    case SurfaceType.Concrete: e.clips = All("step_out"); e.volume = 0.55f; break;
                    case SurfaceType.Metal: e.clips = All("step_metal"); e.volume = 0.5f; break;
                    case SurfaceType.Water: e.clips = All("step_splash"); e.volume = 0.6f; break;
                    case SurfaceType.Carpet: e.clips = All("step_lino"); e.volume = 0.3f; break;
                    case SurfaceType.Wood: e.clips = All("step_in"); e.volume = 0.5f; break;
                    case SurfaceType.Glass: e.clips = All("step_wet"); e.volume = 0.6f; break;
                }
            }
            EditorUtility.SetDirty(bank);
        }

        public static void Player(GameObject go)
        {
            var w = go.GetComponent<PlayerWeapon>();
            if (w) { w.shotClips = All("pistol_shot"); w.shotClip = C("pistol_shot"); w.dryClip = C("dry"); w.reloadClip = C("reload"); w.knifeClip = C("swish"); w.meleeSwingClip = C("swish"); w.meleeHitClip = C("thud"); w.meleeWallClip = C("impact");
                w.blastClips = All("shotgun_shot"); w.pumpClip = C("shotgun_pump"); w.shellClips = All("shotgun_shell"); }
            var lamp = go.GetComponentInChildren<Flashlight>();
            if (lamp) lamp.clickClip = C("switch");
        }

        public static void Enemy(EnemyBrain b, string model)
        {
            var v = b.voice;
            if (v)
            {
                v.rolloffMode = AudioRolloffMode.Logarithmic; v.minDistance = 2f; v.maxDistance = 40f; v.dopplerLevel = 0f;
                if (!b.GetComponent<AudioOcclusion>()) b.gameObject.AddComponent<AudioOcclusion>();
            }
            b.hurtClips = All("flesh");
            if (model == "Rampeur")
            {
                b.idleClips = All("click"); b.chaseClips = All("click");
                b.alertClip = C("screech"); b.attackClip = C("screech"); b.dieClip = C("skitter_die");
            }
            else if (model == "Monteur")
            {
                b.idleClips = All("lm_roar"); b.chaseClips = All("arc");
                b.alertClip = C("charge"); b.attackClip = C("zap"); b.dieClip = C("lm_die");
            }
            else
            {
                // vrais enregistrements (CC0, voir README) : SoundForge ne les réécrit jamais
                b.idleClips = All("zombie_groan"); b.chaseClips = All("zombie_groan");
                b.alertClip = C("zombie_alert"); b.attackClip = C("zombie_attack"); b.dieClip = C("zombie_die");
            }
        }

        public static void WireDoor(Door d)
        {
            if (!d) return;
            var doors = All("door");
            d.openClip = doors.Length > 0 ? doors[Random.Range(0, doors.Length)] : null;
            d.closeClip = C("door_shut"); d.lockedClip = C("locked"); d.unlockClip = C("unlock");
        }

        public static AudioSource Source3D(GameObject go, float min, float max, float volume = 1f, bool linear = false)
        {
            var s = go.GetComponent<AudioSource>();
            if (!s) s = go.AddComponent<AudioSource>();
            s.playOnAwake = false; s.spatialBlend = 1f; s.volume = volume; s.dopplerLevel = 0f;
            s.minDistance = min; s.maxDistance = max;
            s.rolloffMode = linear ? AudioRolloffMode.Linear : AudioRolloffMode.Logarithmic;
            return s;
        }

        public static AudioSource Loop3D(Transform parent, string name, Vector3 at, string clip, float volume, float max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = at;
            var s = Source3D(go, 0.8f, max, volume, true);
            s.clip = C(clip); s.loop = true; s.playOnAwake = true;
            return s;
        }

        /// <summary>Ambiance générale et acoustique des couloirs carrelés.</summary>
        public static void Ambience(GameObject game, Vector3 center, float radius, string room = null)
        {
            var a = game.AddComponent<AmbientAudio>();
            a.drone = C("drone"); a.rain = C("rain"); a.wind = C("wind");
            a.heart = C("heart"); a.stinger = C("stinger"); a.hurt = C("hurt");
            if (room != null) a.room = C(room);
            var rz = new GameObject("Acoustique (carrelage)");
            rz.transform.SetParent(game.transform);
            rz.transform.position = center;
            var zone = rz.AddComponent<AudioReverbZone>();
            zone.reverbPreset = AudioReverbPreset.Hallway;
            zone.minDistance = radius; zone.maxDistance = radius + 5f;
        }
    }
}
