using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Ashgrid
{
    /// <summary>
    /// L'attaque propre à chaque boss, en trois temps : il l'annonce, il frappe, il se découvre.
    /// Le Brancardier charge tout droit et s'assomme contre un mur ; la Couveuse bondit là où elle a entendu un bruit ;
    /// le Chirurgien décharge ses câbles devant lui. Le recul (assez de coups reçus) interrompt l'annonce.
    /// Ajouté tout seul par <see cref="Boss"/>.
    /// </summary>
    [RequireComponent(typeof(Boss))]
    public class BossAttack : MonoBehaviour
    {
        public enum Kind { None, Charge, Leap, Discharge }
        enum Phase { Off, Windup, Strike }

        public Kind kind;
        public AudioClip windupClip, strikeClip, crashClip;
        /// <summary>Il annonce ou porte son attaque.</summary>
        public bool Busy => phase != Phase.Off;

        // charge
        const float ChargeSpeed = 8f, ChargeTime = 1.5f, ChargeWindup = 0.95f, ChargeStun = 2.2f;
        // bond
        const float LeapTime = 0.55f, LeapHeight = 1.2f, LeapWindup = 0.6f, LeapRadius = 1.7f, LoudNoise = 6f;
        // décharge : un cône devant lui
        public const float ArcRange = 7f, ArcHalfAngle = 34f;
        const float ArcWindup = 1.5f, ArcLock = 0.85f, ArcTime = 0.3f;

        Boss boss;
        EnemyBrain brain;
        Phase phase;
        float t, cool, slow;
        Vector3 dir, from, to;
        bool hit, told;
        Light flash;
        LineRenderer[] arcs;

        static Player Hero => GameManager.Instance ? GameManager.Instance.Player : null;

        void Awake()
        {
            boss = GetComponent<Boss>();
            brain = GetComponent<EnemyBrain>();
            if (kind == Kind.None && brain.archetype)
                kind = brain.archetype.id switch { "boss_porter" => Kind.Charge, "boss_brood" => Kind.Leap, "boss_surgeon" => Kind.Discharge, _ => Kind.None };
            cool = 3f;
        }

        void OnEnable() => Noise.Emitted += Hear;
        void OnDisable() { Noise.Emitted -= Hear; Stop(); }

        void OnDestroy()
        {
            if (flash) Destroy(flash.gameObject);
            if (arcs != null) foreach (var a in arcs) if (a) Destroy(a.gameObject);
        }

        /// <summary>La Couveuse ne vise pas le héros : elle vise le bruit qu'il vient de faire. Marcher la laisse sourde.</summary>
        void Hear(Vector3 at, float radius, GameObject source)
        {
            if (kind != Kind.Leap || radius < LoudNoise || !Hero || !source || !source.transform.IsChildOf(Hero.transform)) return;
            float d = Flat(at - transform.position).magnitude;
            if (Ready && d > 2.4f && d < 8f && brain.ClearLine(at + Vector3.up)) Begin(at);
        }

        bool Ready => phase == Phase.Off && cool <= 0f && boss == Boss.Active && brain.Current == EnemyBrain.State.Chase && !brain.Screeching && !brain.Resting;

        /// <summary>Lance l'attaque vers un point (au sol). Rend faux s'il n'est pas en état de le faire.</summary>
        public bool Begin(Vector3 at)
        {
            if (kind == Kind.None || phase != Phase.Off || !brain.BeginSpecial()) return false;
            phase = Phase.Windup; t = 0f; hit = false;
            from = transform.position; to = at;
            dir = Flat(at - from).normalized;
            if (dir == Vector3.zero) dir = transform.forward;
            Play(windupClip ? windupClip : brain.alertClip);
            if (!told)
            {
                told = true;
                GameManager.Instance?.Say(kind switch
                {
                    Kind.Charge => "Il baisse la tête. Il va charger tout droit.",
                    Kind.Leap => "Elle s'est tournée vers le bruit.",
                    _ => "Ses câbles crépitent. Ne restez pas devant lui.",
                }, 3f);
            }
            return true;
        }

        void Update()
        {
            if (phase == Phase.Off)
            {
                cool -= Time.deltaTime;
                var p = Hero;
                if (!p || p.IsDead || !Ready || kind == Kind.Leap) return;
                float d = Flat(p.transform.position - transform.position).magnitude;
                bool inReach = kind == Kind.Charge ? d is > 3.2f and < 11f : d < ArcRange - 0.5f;
                if (inReach && brain.ClearLine(p.ChestPosition)) Begin(p.transform.position);
                return;
            }
            // un recul, ou la mort, coupe l'attaque
            if (brain.Current != EnemyBrain.State.Special) { Stop(); return; }
            t += Time.deltaTime;
            switch (kind)
            {
                case Kind.Charge: Charge(); break;
                case Kind.Leap: Leap(); break;
                case Kind.Discharge: Discharge(); break;
            }
        }

        // --- le Brancardier ------------------------------------------------------------------

        void Charge()
        {
            if (phase == Phase.Windup)
            {
                // il vise, puis sa direction est figée : c'est le moment de s'écarter
                if (Hero && t < ChargeWindup * 0.65f) dir = Flat(Hero.transform.position - transform.position).normalized;
                brain.Turn(dir, 540f);
                if (t < ChargeWindup) return;
                Strike();
                slow = 0f;
            }
            // par petits pas : une image longue ne doit pas le faire passer à travers le héros
            float left = ChargeSpeed * Time.deltaTime;
            while (left > 0f && slow <= 0.06f)
            {
                float step = Mathf.Min(left, 0.2f);
                left -= step;
                // le héros touché l'arrête ; un mur l'assomme
                if (Touch(1.35f, 0.2f)) { Hurt(1.4f, DamageKind.Blunt); End(0.5f); return; }
                float moved = brain.Push(dir * step, ChargeSpeed);
                slow = moved < step * 0.35f ? slow + step / ChargeSpeed : 0f;
            }
            if (slow > 0.06f)
            {
                Play(crashClip);
                Noise.Emit(transform.position, 14f, gameObject);
                GameManager.Instance?.Say("Il s'est assommé. Maintenant !", 2f);
                End(ChargeStun);
            }
            else if (t > ChargeTime) End(0.6f);
        }

        // --- la Couveuse ---------------------------------------------------------------------

        void Leap()
        {
            if (phase == Phase.Windup)
            {
                brain.Turn(dir, 720f);
                if (t < LeapWindup) return;
                Strike();
                from = transform.position;
                float d = Mathf.Min(Flat(to - from).magnitude, 7f);
                to = from + dir * d;
            }
            float k = Mathf.Clamp01(t / LeapTime);
            var want = Vector3.Lerp(from, to, k);
            brain.Push(Flat(want - transform.position), 5f);
            brain.Hop = Mathf.Sin(k * Mathf.PI) * LeapHeight;
            if (k < 1f) return;
            brain.Hop = 0f;
            Play(crashClip);
            if (Touch(LeapRadius, -1f)) Hurt(1.3f, DamageKind.Melee);
            End(1.6f);   // elle se ramasse : le moment de frapper
        }

        // --- le Chirurgien -------------------------------------------------------------------

        void Discharge()
        {
            float k = phase == Phase.Windup ? Mathf.Clamp01(t / ArcWindup) : 1f;
            if (phase == Phase.Windup)
            {
                if (Hero && t < ArcWindup - ArcLock) dir = Flat(Hero.transform.position - transform.position).normalized;
                brain.Turn(dir, 200f);
                Arcs(k * 0.35f, 0.5f + 0.5f * k);
                if (t < ArcWindup) return;
                Strike();
                Noise.Emit(transform.position, 16f, gameObject);
                if (InCone(Hero) && brain.ClearLine(Hero.ChestPosition)) Hurt(1.3f, DamageKind.Arc);
            }
            Arcs(1f - t / ArcTime, 1f);
            if (t > ArcTime) End(1.1f);
        }

        /// <summary>Devant lui, à portée des câbles.</summary>
        public bool InCone(Player p)
        {
            if (!p || p.IsDead) return false;
            var d = Flat(p.transform.position - transform.position);
            return d.magnitude < ArcRange && Vector3.Angle(transform.forward, d) < ArcHalfAngle;
        }

        /// <summary>La lueur et les éclairs : ils dessinent au sol la zone à quitter.</summary>
        void Arcs(float power, float reach)
        {
            power = Mathf.Clamp01(power);
            var chest = transform.position + Vector3.up * 1.4f;
            if (!flash)
            {
                flash = new GameObject("Décharge").AddComponent<Light>();
                flash.type = LightType.Point; flash.range = 9f; flash.color = new Color(0.4f, 0.85f, 1f); flash.shadows = LightShadows.None;
                flash.gameObject.AddComponent<HDAdditionalLightData>();
                var shader = Shader.Find("HDRP/Unlit");
                arcs = new LineRenderer[shader ? 7 : 0];
                for (int i = 0; i < arcs.Length; i++)
                {
                    var l = new GameObject("Éclair").AddComponent<LineRenderer>();
                    l.material = new Material(shader);
                    l.material.SetColor("_UnlitColor", new Color(0.6f, 2.2f, 3f));
                    l.positionCount = 9; l.numCapVertices = 0; l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    arcs[i] = l;
                }
            }
            flash.enabled = power > 0f;
            flash.transform.position = chest + transform.forward * 1.2f;
            flash.intensity = 260f * power * Random.Range(0.6f, 1f);
            for (int i = 0; i < arcs.Length; i++)
            {
                var l = arcs[i];
                l.enabled = power > 0f && Random.value < 0.35f + power;
                l.widthMultiplier = Mathf.Lerp(0.008f, 0.04f, power);
                float a = Mathf.Lerp(-ArcHalfAngle, ArcHalfAngle, i / (arcs.Length - 1f));
                var end = transform.position + Quaternion.Euler(0f, a, 0f) * transform.forward * (ArcRange * reach * Random.Range(0.8f, 1f)) + Vector3.up * 0.1f;
                for (int j = 0; j < l.positionCount; j++)
                {
                    float k = j / (l.positionCount - 1f);
                    l.SetPosition(j, Vector3.Lerp(chest, end, k) + Random.insideUnitSphere * (0.3f * Mathf.Sin(k * Mathf.PI)));
                }
            }
        }

        // --- commun --------------------------------------------------------------------------

        void Strike() { phase = Phase.Strike; t = 0f; Play(strikeClip ? strikeClip : brain.attackClip); }

        /// <summary>Le héros est à moins de « reach », et devant (facing = cosinus minimal ; -1 : tout autour).</summary>
        bool Touch(float reach, float facing)
        {
            var p = Hero;
            if (hit || !p || p.IsDead) return false;
            var d = p.transform.position - transform.position;
            if (Mathf.Abs(d.y) > 2f) return false;
            d = Flat(d);
            return d.magnitude < reach && Vector3.Dot(d.normalized, dir) >= facing && brain.CanTouch();
        }

        void Hurt(float factor, DamageKind how)
        {
            var p = Hero;
            if (hit || !p || !p.Health) return;
            hit = true;
            if (p.Motor) p.Motor.Knock(p.transform.position - transform.position, 4.5f);
            p.Health.TakeDamage(new DamageInfo { amount = brain.archetype.damage * factor * GameSettings.EnemyDamage, kind = how, point = p.ChestPosition, direction = dir, source = gameObject });
        }

        void End(float recover)
        {
            Stop();
            brain.EndSpecial(recover);
        }

        void Stop()
        {
            if (phase != Phase.Off) cool = (boss && boss.Enraged ? 4.5f : 7f) + Random.Range(0f, 2f);
            phase = Phase.Off;
            if (brain) brain.Hop = 0f;
            if (flash) flash.enabled = false;
            if (arcs != null) foreach (var a in arcs) if (a) a.enabled = false;
        }

        void Play(AudioClip c) { if (c && brain.voice) brain.voice.PlayOneShot(c); }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    }
}
