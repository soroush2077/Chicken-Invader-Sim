using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChickenInvader
{
    public enum BossState { Dormant, Entering, Barrage, Special, Enraged, Defeated, Stopped }
    public enum BossSpecialAttack { Dive, SweepingVolley, Crossfire }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(Health), typeof(Rigidbody2D))]
    public sealed class BossController : MonoBehaviour
    {
        private const float EnragedSeconds = 6f;
        private const float CooldownSeconds = 6f;
        [SerializeField] private Transform eggPoint;
        [SerializeField] private BossSpecialAttack specialAttack;
        [SerializeField, Min(0.1f)] private float moveSpeed = 3f;
        [SerializeField, Min(0f)] private float patrolDistance = 3f;
        [SerializeField, Min(0.1f)] private float eggSpeed = 4.5f;
        [SerializeField, Min(1)] private int barrageEggCount = 5;
        [SerializeField, Range(0f, 120f)] private float barrageArc = 48f;
        [SerializeField, Min(0.1f)] private float barrageInterval = 0.9f;
        [SerializeField, Min(0.5f)] private float barrageDuration = 3.5f;
        [SerializeField, Min(0.5f)] private float specialDuration = 2.4f;
        [SerializeField, Range(1, 4)] private int summonCount = 2;
        [SerializeField, Range(1, 99)] private int enrageAtPercent = 30;
        [SerializeField, Min(0)] private int defeatScore = 2000;
        [SerializeField] private BossState state;

        private readonly HashSet<PooledObject> eggs = new HashSet<PooledObject>();
        private readonly List<Rigidbody2D> minions = new List<Rigidbody2D>();
        private Rigidbody2D body;
        private Camera playAreaCamera;
        private Transform player;
        private PrefabPool eggPool;
        private GameObject minionPrefab;
        private Vector2 minimum;
        private Vector2 maximum;
        private Vector2 home;
        private Vector2 specialOrigin;
        private Vector2 diveTarget;
        private float elapsed;
        private double cooldownEndsAt;
        private float nextShot;
        private float nextSummon;

        public BossState CurrentState => state;
        internal int DefeatScore => defeatScore;
        public Health Health { get; private set; }
        public event Action<BossController> Defeated;

        private bool IsFighting => state == BossState.Entering || state == BossState.Barrage ||
            state == BossState.Special || state == BossState.Enraged;

        private void Awake()
        {
            state = BossState.Dormant;
            Health = GetComponent<Health>();
            body = GetComponent<Rigidbody2D>();
        }

        public void Begin(Camera camera, Transform target, PrefabPool projectiles, GameObject summonPrefab)
        {
            if (state != BossState.Dormant || !isActiveAndEnabled || camera == null || !camera.orthographic || target == null ||
                eggPoint == null || projectiles == null || !projectiles.isActiveAndEnabled || summonPrefab == null)
                throw new InvalidOperationException("Boss needs an active controller, orthographic camera, player, Egg Point, EggPool, and minion prefab.");

            var visual = GetComponentInChildren<SpriteRenderer>();
            var hitbox = GetComponent<Collider2D>();
            if (visual == null || hitbox == null || !hitbox.enabled || !hitbox.isTrigger || !CanMove(body) ||
                !Health.enabled || Health.MaxHealth < 1 || Health.BombReaction != BombResponse.PercentageDamage)
                throw new InvalidOperationException("Boss needs a SpriteRenderer, trigger Collider2D, Kinematic Rigidbody2D, and Health set to Percentage Damage.");
            if (specialAttack == BossSpecialAttack.Dive && !HasContactDamage(gameObject))
                throw new InvalidOperationException("The Dive attack needs an enabled ContactDamage component on the boss root.");

            var eggHealth = projectiles.Prefab != null ? projectiles.Prefab.GetComponent<Health>() : null;
            var minionHealth = summonPrefab.GetComponent<Health>();
            if (!IsBombClearable(eggHealth) || !IsBombClearable(minionHealth))
                throw new InvalidOperationException("Eggs and minions need enabled Health set to Instant Kill.");
            if (!CanMove(summonPrefab.GetComponent<Rigidbody2D>()) ||
                !HasContactDamage(summonPrefab) || summonPrefab.GetComponent<PooledObject>() != null)
                throw new InvalidOperationException("The minion prefab needs ContactDamage, a trigger Collider2D, and a Kinematic Rigidbody2D without PooledObject.");

            if (moveSpeed <= 0f || patrolDistance < 0f || eggSpeed <= 0f || barrageEggCount < 1 || barrageInterval <= 0f ||
                barrageDuration < 0.5f || specialDuration < 0.5f || summonCount < 1 || !Enum.IsDefined(typeof(BossSpecialAttack), specialAttack))
                throw new InvalidOperationException("Check the boss movement, attack timing, and summon values.");

            playAreaCamera = camera;
            player = target;
            eggPool = projectiles;
            minionPrefab = summonPrefab;

            float depth = transform.position.z - camera.transform.position.z;
            Vector2 screenMin = camera.ViewportToWorldPoint(new Vector3(0f, 0f, depth));
            Vector2 screenMax = camera.ViewportToWorldPoint(new Vector3(1f, 1f, depth));
            Bounds bounds = visual.bounds;
            bounds.Encapsulate(hitbox.bounds);
            Vector2 origin = transform.position;
            minimum = screenMin - ((Vector2)bounds.min - origin) + Vector2.one * 0.1f;
            maximum = screenMax - ((Vector2)bounds.max - origin) - Vector2.one * 0.1f;
            if (maximum.x < minimum.x || maximum.y < minimum.y)
                throw new InvalidOperationException("The boss is larger than the playable area. Scale down the boss prefab.");

            home = new Vector2((minimum.x + maximum.x) * 0.5f, Mathf.Lerp(minimum.y, maximum.y, 0.84f));
            Vector2 start = new Vector2(home.x, screenMax.y - (bounds.min.y - origin.y) + 0.2f);
            transform.position = new Vector3(start.x, start.y, transform.position.z);
            body.position = start;
            Health.Died += OnDeath;
            EnterState(BossState.Entering);
        }

        private static bool IsBombClearable(Health health) => health != null && health.enabled && health.BombReaction == BombResponse.InstantKill;

        private static bool HasContactDamage(GameObject actor) =>
            actor.TryGetComponent<ContactDamage>(out var damage) && damage.enabled &&
            actor.TryGetComponent<Collider2D>(out var hitbox) && hitbox.enabled && hitbox.isTrigger;

        private static bool CanMove(Rigidbody2D rigidbody) => rigidbody != null && rigidbody.simulated &&
            rigidbody.bodyType == RigidbodyType2D.Kinematic &&
            (rigidbody.constraints & RigidbodyConstraints2D.FreezePosition) == RigidbodyConstraints2D.None;

        private void FixedUpdate()
        {
            if (!IsFighting || Health.IsDead) return;

            bool shouldEnrage = cooldownEndsAt > 0d
                ? Time.fixedTimeAsDouble >= cooldownEndsAt
                : Health.CurrentHealth * 100L <= Health.MaxHealth * (long)enrageAtPercent;
            BossState urgentState = NextState(state, shouldEnrage, false);
            if (urgentState != state) EnterState(urgentState);
            RemoveEscapedMinions();
            elapsed += Time.fixedDeltaTime;
            bool finished = false;
            switch (state)
            {
                case BossState.Entering:
                    finished = MoveTo(home, moveSpeed);
                    break;
                case BossState.Barrage:
                    TickBarrage();
                    finished = elapsed >= barrageDuration;
                    break;
                case BossState.Special:
                    TickSpecial();
                    finished = elapsed >= specialDuration;
                    break;
                case BossState.Enraged:
                    TickEnraged();
                    finished = elapsed >= EnragedSeconds;
                    break;
            }

            BossState next = NextState(state, shouldEnrage, finished);
            if (next != state) EnterState(next);
        }

        internal static BossState NextState(BossState current, bool shouldEnrage, bool stateFinished)
        {
            if (current == BossState.Entering)
            {
                if (!stateFinished) return current;
                return shouldEnrage ? BossState.Enraged : BossState.Barrage;
            }
            if (current == BossState.Enraged) return stateFinished ? BossState.Barrage : current;
            if (current != BossState.Barrage && current != BossState.Special) return current;
            if (shouldEnrage) return BossState.Enraged;
            if (!stateFinished) return current;
            return current == BossState.Barrage ? BossState.Special : BossState.Barrage;
        }

        private void EnterState(BossState next)
        {
            if (state == BossState.Enraged && next == BossState.Barrage)
                cooldownEndsAt = Time.fixedTimeAsDouble + CooldownSeconds;
            state = next;
            elapsed = 0f;
            nextShot = 0.35f;
            nextSummon = 0.5f;
            if (next != BossState.Special) return;
            specialOrigin = body.position;
            float targetX = player != null ? player.position.x : home.x;
            diveTarget = new Vector2(Mathf.Clamp(targetX, minimum.x, maximum.x),
                Mathf.Lerp(minimum.y, home.y, 0.12f));
        }

        private void TickBarrage()
        {
            Patrol(1f);
            if (elapsed < nextShot) return;
            FireFan(Vector2.down, barrageEggCount, barrageArc, eggSpeed);
            nextShot = elapsed + barrageInterval;
        }

        private void TickSpecial()
        {
            float progress = Mathf.Clamp01(elapsed / specialDuration);
            if (specialAttack == BossSpecialAttack.Dive)
            {
                const float windup = 0.25f;
                const float bottomOfDive = 0.6f;
                if (progress < windup) return;
                Vector2 point = progress < bottomOfDive
                    ? Vector2.Lerp(specialOrigin, diveTarget, Mathf.InverseLerp(windup, bottomOfDive, progress))
                    : Vector2.Lerp(diveTarget, specialOrigin, Mathf.InverseLerp(bottomOfDive, 1f, progress));
                body.MovePosition(point);
                return;
            }

            if (elapsed < nextShot) return;
            if (specialAttack == BossSpecialAttack.SweepingVolley)
                FireFan(Rotate(Vector2.down, Mathf.Lerp(-50f, 50f, progress)), 2, 9f, eggSpeed * 1.25f);
            else
            {
                FireFan(Rotate(Vector2.down, 27f), 3, 18f, eggSpeed * 1.25f, -1f);
                FireFan(Rotate(Vector2.down, -27f), 3, 18f, eggSpeed * 1.25f, 1f);
            }
            nextShot = elapsed + (specialAttack == BossSpecialAttack.SweepingVolley ? 0.18f : 0.65f);
        }

        private void TickEnraged()
        {
            Patrol(1.35f);
            if (elapsed >= nextShot)
            {
                Vector2 aim = player != null ? (Vector2)(player.position - eggPoint.position) : Vector2.down;
                aim.y = Mathf.Min(aim.y, -Mathf.Max(Mathf.Abs(aim.x), 0.5f));
                FireFan(aim.normalized, barrageEggCount + 1, barrageArc, eggSpeed * 1.25f);
                nextShot = elapsed + barrageInterval * 0.55f;
            }

            if (elapsed < nextSummon) return;
            nextSummon = elapsed + 3f;
            if (minions.Count + summonCount <= summonCount * 2) SummonMinions();
        }

        private void RemoveEscapedMinions()
        {
            for (int i = minions.Count - 1; i >= 0; i--)
            {
                var minion = minions[i];
                if (minion == null)
                {
                    minions.RemoveAt(i);
                    continue;
                }
                Vector3 viewport = playAreaCamera.WorldToViewportPoint(minion.transform.position);
                if (viewport.x >= -0.2f && viewport.x <= 1.2f && viewport.y >= -0.2f) continue;
                minions.RemoveAt(i);
                RemoveMinion(minion);
            }
        }

        private void SummonMinions()
        {
            for (int i = 0; i < summonCount; i++)
            {
                Vector3 position = eggPoint.position + Vector3.right * (i - (summonCount - 1) * 0.5f) * 0.85f;
                var minion = Instantiate(minionPrefab, position, Quaternion.identity);
                if (minion.scene != gameObject.scene) SceneManager.MoveGameObjectToScene(minion, gameObject.scene);
                minion.transform.localScale *= 0.65f;
                if (minion.TryGetComponent<ChickenController>(out var controller)) controller.enabled = false;
                minion.SetActive(true);
                var minionBody = minion.GetComponent<Rigidbody2D>();
                Vector2 aim = player != null ? (Vector2)(player.position - position) : Vector2.down;
                aim.y = Mathf.Min(aim.y, -0.75f);
                minionBody.linearVelocity = aim.normalized * (eggSpeed * 0.85f);
                minions.Add(minionBody);
            }
        }

        private void Patrol(float speedMultiplier)
        {
            float x = home.x + Mathf.Sin(elapsed * 1.15f * speedMultiplier) * patrolDistance;
            MoveTo(new Vector2(Mathf.Clamp(x, minimum.x, maximum.x), home.y), moveSpeed * speedMultiplier);
        }

        private bool MoveTo(Vector2 destination, float speed)
        {
            Vector2 next = Vector2.MoveTowards(body.position, destination, speed * Time.fixedDeltaTime);
            body.MovePosition(next);
            return next == destination;
        }

        private void FireFan(Vector2 direction, int count, float arc, float speed, float xOffset = 0f)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = count == 1 ? 0f : Mathf.Lerp(-arc * 0.5f, arc * 0.5f, i / (float)(count - 1));
                Vector2 heading = Rotate(direction, angle);
                var egg = eggPool.Spawn(eggPoint.position + Vector3.right * xOffset, Quaternion.identity, heading * speed);
                eggs.Add(egg);
                egg.Despawned += OnEggDespawned;
            }
            GameAudio.Play(AudioCue.LayEgg);
        }

        private static Vector2 Rotate(Vector2 direction, float angle) => Quaternion.Euler(0f, 0f, angle) * direction;

        private void OnEggDespawned(PooledObject egg)
        {
            egg.Despawned -= OnEggDespawned;
            eggs.Remove(egg);
        }

        private void OnDeath()
        {
            if (!IsFighting) return;
            Finish(BossState.Defeated);
            Defeated?.Invoke(this);
        }

        public void StopFight()
        {
            if (state == BossState.Defeated) return;
            if (state != BossState.Stopped) Finish(BossState.Stopped);
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void OnDisable()
        {
            if (IsFighting) Finish(BossState.Stopped);
        }

        private void Finish(BossState endState)
        {
            state = endState;
            if (Health != null) Health.Died -= OnDeath;
            if (body != null) body.linearVelocity = Vector2.zero;
            foreach (var egg in eggs)
            {
                if (egg == null) continue;
                egg.Despawned -= OnEggDespawned;
                egg.Despawn();
            }
            eggs.Clear();

            foreach (var minion in minions)
                if (minion != null) RemoveMinion(minion);
            minions.Clear();
        }

        private void RemoveMinion(Rigidbody2D minion)
        {
            minion.gameObject.SetActive(false);
            Destroy(minion.gameObject);
        }
    }
}
