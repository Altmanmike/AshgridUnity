using UnityEngine;

namespace Ashgrid
{
    /// <summary>
    /// Deux armes à feu. Fusil à pompe : une gerbe de plombs, terrible de près, une cartouche à la fois.
    /// Pistolet de service : la visée se resserre à l'arrêt, chargeur de 10, balles prises dans l'inventaire.
    /// Sans viser, le bouton de tir (ou V) frappe : avec le pied-de-biche, un coup lourd qui déséquilibre
    /// (3 coups au corps ou 2 à la tête pour un Grillé) ; sans lui, un coup de couteau.
    /// Le coup part vers ce qu'on regarde (ou le monstre le plus proche devant) et porte au milieu du geste.
    /// </summary>
    public class PlayerWeapon : MonoBehaviour
    {
        [Header("Objets")]
        public ItemDefinition pistolItem;
        public ItemDefinition ammoItem;
        public ItemDefinition shotgunItem;
        public ItemDefinition shellItem;

        [Header("Tir")]
        public LayerMask shootMask = ~0;
        public float range = 60f;
        public float fireInterval = 0.32f;
        [Tooltip("Point de départ des balles (bout du canon). Sinon : la poitrine.")]
        public Transform muzzle;
        public Light muzzleFlash;
        public GameObject impactPrefab;

        [Header("Sons")]
        public AudioSource audioSource;
        [Tooltip("Variantes du coup de feu, tirées au hasard. Vide : shotClip.")]
        public AudioClip[] shotClips;
        public AudioClip shotClip, dryClip, reloadClip, knifeClip;

        [Header("Sons du fusil à pompe")]
        public AudioClip[] blastClips;
        public AudioClip[] shellClips;
        public AudioClip pumpClip;

        [Header("Corps à corps")]
        [Tooltip("Arme de main (pied-de-biche) : si elle est dans l'inventaire, elle remplace le couteau.")]
        public ItemDefinition meleeItem;
        public AudioClip meleeSwingClip, meleeHitClip, meleeWallClip;

        public enum Gun { Pistol, Shotgun }

        /// <summary>Balles dans le pistolet.</summary>
        public int Magazine { get; set; }
        /// <summary>Cartouches dans le tube du fusil.</summary>
        public int Shells { get; set; }
        /// <summary>L'arme choisie. Rangée dans la malle, elle laisse la place à l'autre.</summary>
        public Gun Current { get; private set; }
        /// <summary>Le fusil est l'arme en main (visée ou non).</summary>
        public bool Shotgun => Current == Gun.Shotgun && HasShotgun;
        public bool HasShotgun => shotgunItem && player && player.Inventory && player.Inventory.Has(shotgunItem);
        /// <summary>Munitions dans l'arme en main, et ce qu'elle peut contenir.</summary>
        public int Loaded => Shotgun ? Shells : Magazine;
        public int Capacity => Shotgun ? (tune ? tune.tube : 5) : tune ? tune.magazine : 10;
        /// <summary>Secondes depuis le dernier coup de fusil (pour le geste de la pompe).</summary>
        public float BlastT { get; private set; } = 99f;
        /// <summary>Avancement de la cartouche qu'on glisse (0 à 1), -1 sinon.</summary>
        public float ShellT => Shotgun && Reloading ? 1f - Mathf.Clamp01(reloadT / ShellTime) : -1f;
        /// <summary>Secondes depuis le dernier coup de pistolet, et avancement de son rechargement (0 à 1).</summary>
        public float FireT { get; private set; } = 99f;
        public float ReloadT => Reloading && !Shotgun ? 1f - reloadT / (tune ? tune.reloadTime : 1.7f) : 0f;
        public bool JustSwapped => swapT > 0f;
        float ShellTime => tune ? tune.shellTime : 0.55f;
        float PumpTime => tune ? tune.pumpTime : 0.95f;
        /// <summary>Le claquement de la pompe, après le tir.</summary>
        public const float PumpAt = 0.3f;
        public bool Aiming { get; private set; }
        /// <summary>0 = visée large, 1 = resserrée.</summary>
        public float Focus { get; private set; }
        /// <summary>Écart maximal d'une balle autour du centre, en degrés. Le viseur montre la même valeur.</summary>
        public float Spread => !tune ? 2f : Shotgun ? Mathf.Lerp(tune.shotgunWide, tune.shotgunTight, Focus)
                                                   : Mathf.Lerp(tune.spreadWide, tune.spreadTight, Focus);
        public bool Reloading => reloadT > 0f;
        /// <summary>Temps écoulé depuis le début du coup (s), -1 si aucun coup en cours.</summary>
        public float SwingT { get; private set; } = -1f;
        /// <summary>Le coup en cours est donné avec l'arme de main (sinon : couteau).</summary>
        public bool SwingHeavy { get; private set; }
        public bool HasMelee => meleeItem && player && player.Inventory && player.Inventory.Has(meleeItem);
        /// <summary>Pied-de-biche : armé jusqu'à HeavyWindup, abattu en HeavySlam ; le coup porte aux deux tiers de la descente.</summary>
        public const float HeavyLength = 0.78f, HeavyWindup = 0.22f, HeavySlam = 0.12f, HeavyStrike = 0.31f, LightLength = 0.5f, LightStrike = 0.14f;

        static readonly int FireId = Animator.StringToHash("Fire");
        static readonly int ReloadId = Animator.StringToHash("Reload");
        static readonly int KnifeId = Animator.StringToHash("Knife");

        Player player;
        GameTuning tune;
        float cool, reloadT, flashT, knifeT, swapT;
        bool swingStruck, pumped = true, stopLoading, aimHeld;
        Vector3 swingDir;
        static readonly RaycastHit[] meleeHits = new RaycastHit[16];

        void Awake()
        {
            player = GetComponent<Player>();
            var gm = GameManager.Instance;
            tune = gm ? gm.tuning : null;
            Magazine = tune ? tune.startMagazine : 7;
            Shells = tune ? tune.startShells : 3;
            if (gm && gm.items)
            {
                if (!pistolItem) pistolItem = gm.items.Get("pistol");
                if (!ammoItem) ammoItem = gm.items.Get("ammo");
                if (!shotgunItem) shotgunItem = gm.items.Get("shotgun");
                if (!shellItem) shellItem = gm.items.Get("shell");
                if (!meleeItem) meleeItem = gm.items.Get("crowbar");
            }
            if (muzzleFlash) muzzleFlash.enabled = false;
        }

        public bool HasPistol => !pistolItem || player.Inventory.Has(pistolItem);
        bool HasGun => Shotgun || HasPistol;
        ItemDefinition Feed => Shotgun ? shellItem : ammoItem;
        public int Reserve => Feed ? player.Inventory.Count(Feed) : 0;

        // --- choix de l'arme ------------------------------------------------------------------

        public bool CanEquip(ItemDefinition item) => item && (item == pistolItem || item == shotgunItem) && player.Inventory.Has(item);

        /// <summary>Prend cette arme à feu en main. Faux si ce n'en est pas une, ou si elle n'est pas dans le sac.</summary>
        public bool Equip(ItemDefinition item)
        {
            if (!CanEquip(item)) return false;
            var want = item == shotgunItem ? Gun.Shotgun : Gun.Pistol;
            swapT = 1f;
            if (want == Current) return true;
            Current = want;
            reloadT = 0f; Focus = 0f; cool = 0.35f;   // le temps de la lever
            pumped = true;
            Play(Shotgun ? pumpClip : reloadClip, 0.5f);
            return true;
        }

        /// <summary>« Utiliser » des munitions : prend l'arme qui va avec, et la charge.</summary>
        public void LoadWith(ItemDefinition ammo)
        {
            var gun = ammo == shellItem ? shotgunItem : pistolItem;
            if (gun && !Equip(gun)) { GameManager.Instance?.Say("Pas d'arme pour ces munitions.", 2.5f); return; }
            StartReload();
        }

        public void Restore(int gun)
        {
            Current = gun == (int)Gun.Shotgun ? Gun.Shotgun : Gun.Pistol;
            reloadT = 0f; pumped = true;
        }

        void Swap(int asked)
        {
            if (asked == 0) return;
            bool toShotgun = asked == 2 || asked == -1 && !Shotgun;
            var item = toShotgun ? shotgunItem : pistolItem;
            if (toShotgun != Shotgun) Equip(item);
        }

        void Update()
        {
            var gm = GameManager.Instance;
            bool ui = gm && gm.UiOpen;
            cool -= Time.deltaTime;
            knifeT -= Time.deltaTime;
            swapT -= Time.deltaTime;
            BlastT += Time.deltaTime;
            FireT += Time.deltaTime;
            if (!pumped && BlastT >= PumpAt) { pumped = true; Play(pumpClip, 0.9f); }
            if (Current == Gun.Shotgun && !HasShotgun) { Current = Gun.Pistol; reloadT = 0f; }
            if (flashT > 0f && (flashT -= Time.deltaTime) <= 0f && muzzleFlash) muzzleFlash.enabled = false;

            if (reloadT > 0f && (reloadT -= Time.deltaTime) <= 0f) FinishReload();
            SwingUpdate();

            var input = player.Input;
            bool aimPressed = input.Aim && !aimHeld;
            aimHeld = input.Aim;
            // viser ou tirer interrompt le chargement du fusil : la cartouche en cours est la dernière
            if (Shotgun && Reloading && !ui && (aimPressed || input.FirePressed)) stopLoading = true;
            bool busy = ui || player.IsDead || Reloading || knifeT > 0f || (player.Motor && player.Motor.Stun > 0f);
            Aiming = !busy && HasGun && (input.Aim || ForceAim);

            float focusTime = tune ? tune.focusTime : 0.9f;
            bool still = player.Motor && player.Motor.Speed < 0.3f;
            Focus = Aiming ? Mathf.MoveTowards(Focus, still ? 1f : 0.35f, Time.deltaTime / focusTime) : 0f;

            if (busy) return;
            Swap(input.GunPressed);
            if (input.FirePressed)
            {
                if (Aiming) Shoot(); else Melee();
            }
            else if (input.KnifePressed && !Aiming) Melee();
            else if (input.ReloadPressed) StartReload();
        }

        /// <summary>Pour les contrôles automatiques : vise, et tire, sans clavier ni souris.</summary>
        public bool ForceAim { get; set; }
        public void Fire() { if (Aiming) Shoot(); }

        void Shoot()
        {
            if (cool > 0f) return;
            cool = fireInterval;
            if (Loaded <= 0)
            {
                Play(dryClip, 0.5f);
                if (Reserve > 0) StartReload();
                else GameManager.Instance?.Say("Plus de munitions.", 2f);
                return;
            }
            if (Shotgun) { Blast(); return; }
            Magazine--;
            FireT = 0f;
            Play(shotClips != null && shotClips.Length > 0 ? shotClips[Random.Range(0, shotClips.Length)] : shotClip, 1f);
            if (muzzleFlash) { muzzleFlash.enabled = true; flashT = 0.05f; }
            if (player.Animator) player.Animator.TrySetTrigger(FireId);
            Noise.Emit(transform.position, tune ? tune.noiseShot : 32f, gameObject);

            if (Trace(Random.Range(0f, Spread), out var hit, out var way))
                HitSomething(hit, way, tune ? tune.bulletDamage : 12f, DamageKind.Bullet);
            Focus *= 0.35f;
        }

        /// <summary>Un projectile, à « off » degrés du centre de l'écran : du canon vers le point visé depuis la caméra.</summary>
        bool Trace(float off, out RaycastHit hit, out Vector3 way)
        {
            var cam = player.Cam;
            Ray ray = cam ? cam.AimRay : new Ray(player.ChestPosition, transform.forward);
            var dir = Quaternion.AngleAxis(Random.Range(0f, 360f), ray.direction)
                    * Quaternion.AngleAxis(off, Vector3.Cross(ray.direction, Vector3.up).normalized)
                    * ray.direction;
            var aimPoint = ray.origin + dir * range;
            if (Physics.Raycast(ray.origin, dir, out var camHit, range, shootMask, QueryTriggerInteraction.Ignore)
                && !camHit.transform.IsChildOf(transform))
                aimPoint = camHit.point;
            var chest = player.ChestPosition;
            var from = muzzle ? muzzle.position : chest;
            // un monstre collé au héros a déjà le canon dans le corps : le coup part alors de la poitrine
            if (Physics.Linecast(chest, from, shootMask, QueryTriggerInteraction.Ignore)) from = chest;
            var shot = aimPoint - from;
            way = shot.normalized;
            return Physics.Raycast(from, way, out hit, shot.magnitude + 0.5f, shootMask, QueryTriggerInteraction.Ignore);
        }

        // --- fusil à pompe --------------------------------------------------------------------

        class Wound { public float amount, best; public BodyPart part; public Vector3 point, dir; }
        readonly System.Collections.Generic.Dictionary<IDamageable, Wound> wounds = new();

        /// <summary>Une gerbe de plombs. Chaque cible reçoit ses plombs en un seul coup, plus faible avec la distance.</summary>
        void Blast()
        {
            cool = PumpTime;
            Shells--;
            BlastT = 0f; pumped = false;
            Play(blastClips != null && blastClips.Length > 0 ? blastClips[Random.Range(0, blastClips.Length)] : shotClip, 1f);
            if (muzzleFlash) { muzzleFlash.enabled = true; flashT = 0.07f; }
            if (player.Animator) player.Animator.TrySetTrigger(FireId);
            if (player.Cam) player.Cam.Kick(2.6f);
            Noise.Emit(transform.position, tune ? tune.noiseShotgun : 40f, gameObject);

            int n = tune ? tune.pellets : 9;
            float each = tune ? tune.pelletDamage : 7f, spread = Spread;
            wounds.Clear();
            for (int i = 0; i < n; i++)
            {
                // racine : les plombs se répartissent sur tout le disque, sans se tasser au centre
                if (!Trace(spread * Mathf.Sqrt((i + Random.value) / n), out var hit, out var way)) continue;
                var box = hit.collider.GetComponent<Hitbox>();
                var target = box ? box.Owner : hit.collider.GetComponentInParent<IDamageable>();
                if (target == null || ReferenceEquals(target, player.Health)) { HitSomething(hit, way, 0f, DamageKind.Shell); continue; }
                var part = box ? box.part : BodyPart.Body;
                float d = Vector3.Distance(player.ChestPosition, hit.point);
                float dmg = each * (tune ? Mathf.Lerp(1f, tune.pelletFar, Mathf.InverseLerp(tune.pelletNear, tune.pelletFarAt, d)) : 1f);
                if (tune) dmg *= part == BodyPart.Head ? tune.pelletHeadMultiplier : part == BodyPart.Legs ? tune.legMultiplier : 1f;
                if (!wounds.TryGetValue(target, out var w)) wounds[target] = w = new Wound { dir = way, point = hit.point, part = part };
                w.amount += dmg;
                if (dmg > w.best) { w.best = dmg; w.part = part; w.point = hit.point; }
            }
            foreach (var kv in wounds)
                kv.Key.TakeDamage(new DamageInfo { amount = kv.Value.amount, part = kv.Value.part, kind = DamageKind.Shell, point = kv.Value.point, direction = kv.Value.dir, source = gameObject });
            Focus *= 0.2f;
        }

        void HitSomething(RaycastHit hit, Vector3 dir, float damage, DamageKind kind)
        {
            var box = hit.collider.GetComponent<Hitbox>();
            var part = box ? box.part : BodyPart.Body;
            var target = box ? box.Owner : hit.collider.GetComponentInParent<IDamageable>();
            if (target != null && !ReferenceEquals(target, player.Health))
            {
                if (kind == DamageKind.Bullet && tune)
                    damage *= part == BodyPart.Head ? tune.headMultiplier : part == BodyPart.Legs ? tune.legMultiplier : 1f;
                target.TakeDamage(new DamageInfo { amount = damage, part = part, kind = kind, point = hit.point, direction = dir, source = gameObject });
            }
            else if (impactPrefab)
            {
                var fx = Instantiate(impactPrefab, hit.point, Quaternion.LookRotation(hit.normal));
                Destroy(fx, 4f);
            }
        }

        // --- corps à corps --------------------------------------------------------------------

        /// <summary>Un coup, hors visée : pied-de-biche s'il est dans le sac, sinon le couteau.</summary>
        public void Swing() { if (!Aiming && !Reloading) Melee(); }

        void Melee()
        {
            if (SwingT >= 0f) return;
            SwingHeavy = HasMelee;
            float len = SwingHeavy ? HeavyLength : LightLength;
            SwingT = 0f; swingStruck = false;
            knifeT = len;                                              // ni tir ni visée pendant le geste
            if (player.Motor) player.Motor.Stun = len * (SwingHeavy ? 0.75f : 0.6f);
            swingDir = MeleeDirection();
            if (player.Animator) player.Animator.TrySetTrigger(KnifeId);
            Play(SwingHeavy && meleeSwingClip ? meleeSwingClip : knifeClip, SwingHeavy ? 1f : 0.8f);
        }

        /// <summary>Vers le monstre le plus proche devant (2,4 m, 70°), sinon là où regarde la caméra.</summary>
        Vector3 MeleeDirection()
        {
            var look = player.Cam ? player.Cam.transform.forward : transform.forward;
            look.y = 0f;
            if (look.sqrMagnitude < 1e-4f) look = transform.forward;
            look.Normalize();
            Vector3 best = look; float bestD = 2.4f;
            foreach (var e in EnemyBrain.All)
            {
                if (!e || e.Current is EnemyBrain.State.Dead or EnemyBrain.State.Dormant) continue;
                var to = e.transform.position - transform.position; to.y = 0f;
                float d = to.magnitude;
                if (d < bestD && d > 0.01f && Vector3.Angle(look, to) < 70f) { bestD = d; best = to / d; }
            }
            return best;
        }

        void SwingUpdate()
        {
            if (SwingT < 0f) return;
            SwingT += Time.deltaTime;
            float strike = SwingHeavy ? HeavyStrike : LightStrike;
            // il pivote vers sa cible pendant l'élan
            if (SwingT < strike + 0.05f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(swingDir), 900f * Time.deltaTime);
            if (!swingStruck && SwingT >= strike) { swingStruck = true; Strike(); }
            if (SwingT >= (SwingHeavy ? HeavyLength : LightLength)) SwingT = -1f;
        }

        void Strike()
        {
            var fwd = swingDir;
            var origin = player.ChestPosition - fwd * 0.3f;
            float range = SwingHeavy ? 1.75f : 1.25f, radius = SwingHeavy ? 0.45f : 0.35f;
            int n = Physics.SphereCastNonAlloc(origin, radius, fwd, meleeHits, range + 0.3f, shootMask, QueryTriggerInteraction.Ignore);
            // la cible la plus proche ; si sa tête est dans l'arc du coup, c'est elle qu'on touche
            IDamageable target = null; RaycastHit at = default; float bestD = float.MaxValue; bool wall = false;
            for (int i = 0; i < n; i++)
            {
                var h = meleeHits[i];
                if (h.transform.IsChildOf(transform)) continue;
                var box = h.collider.GetComponent<Hitbox>();
                var t = box ? box.Owner : h.collider.GetComponentInParent<IDamageable>();
                if (t == null) { if (h.distance > 0f) wall = true; continue; }
                if (h.distance < bestD) { bestD = h.distance; target = t; at = h; }
            }
            if (target == null)
            {
                if (wall) Play(meleeWallClip, 0.7f);
                return;
            }
            var part = BodyPart.Body;
            for (int i = 0; i < n; i++)
            {
                var box = meleeHits[i].collider.GetComponent<Hitbox>();
                if (box && box.part == BodyPart.Head && ReferenceEquals(box.Owner, target)) { part = BodyPart.Head; at = meleeHits[i]; break; }
            }
            float dmg = SwingHeavy ? (tune ? tune.meleeDamage : 24f) * (part == BodyPart.Head ? (tune ? tune.meleeHeadMultiplier : 1.5f) : 1f)
                                   : (tune ? tune.knifeDamage : 9f);
            var point = at.point == Vector3.zero ? at.collider.bounds.center : at.point;
            target.TakeDamage(new DamageInfo { amount = dmg, part = part, kind = SwingHeavy ? DamageKind.Blunt : DamageKind.Knife, point = point, direction = fwd, source = gameObject });
            if (SwingHeavy) Play(meleeHitClip, 1f);
            Noise.Emit(transform.position, SwingHeavy ? 8f : 4f, gameObject);
        }

        public void StartReload()
        {
            if (Reloading || Loaded >= Capacity) return;
            if (Reserve <= 0) { Play(dryClip, 0.5f); GameManager.Instance?.Say(Shotgun ? "Aucune cartouche dans l'inventaire." : "Aucune balle dans l'inventaire.", 2.5f); return; }
            if (Shotgun) { stopLoading = false; reloadT = ShellTime; PlayShell(); return; }   // on peut marcher en chargeant
            reloadT = tune ? tune.reloadTime : 1.7f;
            if (player.Motor) player.Motor.Stun = reloadT * 0.6f;
            if (player.Animator) player.Animator.TrySetTrigger(ReloadId);
            Play(reloadClip, 0.8f);
        }

        void FinishReload()
        {
            if (Shotgun)
            {
                // une cartouche à la fois, jusqu'au tube plein ou jusqu'à ce qu'on vise
                if (Reserve > 0 && Shells < Capacity) { player.Inventory.Take(shellItem, 1); Shells++; }
                if (!stopLoading && Reserve > 0 && Shells < Capacity) { reloadT = ShellTime; PlayShell(); }
                else { reloadT = 0f; cool = 0.35f; Play(pumpClip, 0.7f); }
                return;
            }
            int k = Mathf.Min(Capacity - Magazine, Reserve);
            if (ammoItem) player.Inventory.Take(ammoItem, k);
            Magazine += k;
        }

        void PlayShell() { if (shellClips != null && shellClips.Length > 0) Play(shellClips[Random.Range(0, shellClips.Length)], 0.9f); }

        void Play(AudioClip clip, float vol)
        {
            if (clip && audioSource) audioSource.PlayOneShot(clip, vol);
        }
    }
}
