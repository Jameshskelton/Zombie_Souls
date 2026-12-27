using System.Collections.Generic;
using UnityEngine;

namespace LastBlock
{
    public enum ZombieState { Free, Attacking, HitStun, Dead }

    // Both manual and autonomous attacks use the same 60 Hz movement,
    // commitment, pose sampling, contact, interruption and recovery rules.
    [RequireComponent(typeof(CharacterController), typeof(Vitals))]
    public sealed class Zombie : MonoBehaviour, IDamageable
    {
        public BodyPose pose;
        public MoveData[] moves;
        public DuelDamage Injury {get;}=new DuelDamage();
        readonly MoveData[] bite={new MoveData {id="Bite",strikeKind=StrikeKind.Bite,
            startupTicks=22,activeTicks=7,recoveryTicks=31,damage=12,fistRadius=.17f}};
        public MoveData[] Options=>Injury.NeedsBite ? bite : moves;
        public float ChestHeight=>Injury.Crawling ? .48f : 1.3f;
        public bool CriticalReceived {get;private set;}
        public bool CounterReceived {get;private set;}
        float standingHeight;
        Vector3 standingCenter;
        public float approachSpeed = 2.2f;
        public float engageDistance = 1.0f;
        public float gravity = 21f;
        [Header("Autonomous duel")]
        [SerializeField] bool autonomous = true;
        [Min(1)] public int reactionTicks = 12;
        [Range(0,1)] public float aggression = .72f;
        [Min(0)] public float awarenessRange = 22f;
        public int seed = 413;
        public bool Autonomous => autonomous;
        public readonly ZombieBrain Brain = new ZombieBrain();

        public void SetAutonomous(bool enabledAI)
        {
            if (autonomous == enabledAI) return;
            autonomous = enabledAI;
            Brain.Reset(this);
        }

        public string Action { get; private set; }
        public ZombieState State { get; private set; } = ZombieState.Free;
        public MovePhase CurrentPhase => State == ZombieState.Attacking && currentMove != null
            ? currentMove.PhaseAt(attackTick) : MovePhase.Done;
        public int ActionTick => State switch
        {
            ZombieState.Attacking => attackTick,
            ZombieState.HitStun => hitStunTicks,
            _ => 0
        };
        public bool IsDead => State == ZombieState.Dead;
        public bool Invulnerable => false;
        public Vitals Vitals => vitals;
        public HitLog HitLog => hitLog;
        public string LastRejection { get; private set; } = "";
        public int TriggeredAttacks { get; private set; }

        CharacterController capsule;
        Vitals vitals;
        Vector3 spawn;
        Quaternion spawnFacing;
        Vector3 velocity;
        float vertical, leapGravity;
        MoveData currentMove;
        int attackTick, nextAttackId = 1, hitStunTicks;
        Vector3 attackDir, startFoot, prevHandPos, leapVelocity;

        readonly HashSet<Object> hitThisAttack = new HashSet<Object>();
        readonly HitLog hitLog = new HitLog();
        readonly List<string> rejections = new List<string>();
        Survivor player;

        void Awake()
        {
            capsule = GetComponent<CharacterController>();
            vitals = GetComponent<Vitals>();
            standingHeight=capsule.height; standingCenter=capsule.center;
            spawn = transform.position;
            spawnFacing = transform.rotation;
            if (moves == null || moves.Length == 0) moves = ZombieMoves.Defaults();
        }

        void Start() => ResetZombie();

        internal void SimulateTick(Survivor target)
        {
            player = target;
            // A survivor strike already sampled recoil this tick. Keep its
            // first frame and the full stun duration through the contact pause.
            if (State==ZombieState.HitStun && player && player.Impact?.Remaining>0) return;
            const float dt = CombatMath.TickDuration;
            vitals.Tick(dt);
            if (!IsDead) Injury.Tick();
            bool grounded = capsule.isGrounded;
            if (grounded && vertical < 0) vertical = -3;
            if (autonomous) Brain.Advance();
            StepCombat();

            Vector3 travel;
            if (State == ZombieState.Attacking && currentMove != null)
            {
                Action = currentMove.id;
                travel = transform.forward * (MotionTree.Root(currentMove,attackTick) - MotionTree.Root(currentMove,attackTick-1));
            }
            else if (State == ZombieState.HitStun)
            {
                travel = velocity * dt;
                Action = Injury.Broken ? "Stance broken" : "HitStun";
                pose?.Recoil(velocity,hitStunTicks);
                velocity *= 1 - MotionMath.Damp(6f,dt);
            }
            else if (State == ZombieState.Dead)
            {
                travel = Vector3.zero;
                Action = "Dead";
            }
            else
            {
                travel = Vector3.zero;
                Action = "Idle";
                if (player != null && !player.IsDead)
                {
                    var delta = player.transform.position - transform.position;
                    delta.y = 0;
                    var direction = autonomous ? Brain.Decide(this, player, grounded)
                        : delta.magnitude > engageDistance ? delta.normalized : Vector3.zero;
                    if (State == ZombieState.Free)
                    {
                        bool moving = direction.sqrMagnitude > .001f;
                        var facing = moving ? direction : delta;
                        if (facing.sqrMagnitude > .001f)
                            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                                Quaternion.LookRotation(facing), (moving ? 240f : 360f) * dt);
                        if (moving)
                        {
                            Action = Injury.Crawling ? "Crawl" : Injury.Limping ? "Limp" : "Shamble";
                            travel = direction * approachSpeed * Injury.Speed * dt;
                        }
                    }
                }
            }
            if (State == ZombieState.Attacking && currentMove.strikeKind == StrikeKind.JumpStrike
                && attackTick <= currentMove.startupTicks + currentMove.activeTicks)
                travel += leapVelocity * dt;
            if (grounded && vertical <= 0) leapGravity = 0;
            float fall = leapGravity > 0 ? leapGravity : gravity;
            travel.y = vertical * dt - .5f * fall * dt * dt;
            vertical -= fall * dt;
            var beforeMove = transform.position;
            var flags = capsule.Move(travel);
            if (State == ZombieState.Free)
            {
                var actual = (transform.position-beforeMove)/dt;
                actual.y = 0;
                pose?.Locomotion(transform.InverseTransformDirection(actual), !capsule.isGrounded, false, false, dt,
                    player && !player.IsDead ? player.transform : null);
            }
            if ((flags & CollisionFlags.Above) != 0) vertical = Mathf.Min(vertical, 0);
            if (State == ZombieState.Attacking && attackTick > 0) SampleContact();
            if (pose && (State==ZombieState.Free || State==ZombieState.HitStun))
                pose.Injuries(Injury,State==ZombieState.Free && travel.x*travel.x+travel.z*travel.z>.000001f,0,State==ZombieState.HitStun);
            if (transform.position.y < -8) ResetZombie();
        }

        /// <summary>Fire a scripted attack by index into <see cref="moves"/>.
        /// Ignored unless the zombie is free and alive.</summary>
        public bool TriggerAttack(int index)
        {
            if (player == null || player.IsDead || State != ZombieState.Free || index < 0 || index >= Options.Length || !Injury.Allows(Options[index])) return false;
            return StartAttack(Options[index]);
        }

        bool StartAttack(MoveData move)
        {
            Action = move.id;
            currentMove = move;
            attackTick = 0;
            LastRejection = "";
            leapVelocity = Vector3.zero;
            State = ZombieState.Attacking;
            attackDir = player != null ? player.transform.position - transform.position
                : transform.forward;
            attackDir.y = 0;
            attackDir = attackDir.sqrMagnitude > .001f ? attackDir.normalized : transform.forward;
            transform.rotation = Quaternion.LookRotation(attackDir);
            if (move.strikeKind == StrikeKind.JumpStrike && player != null)
            {
                // Land during the active window. Commit to the launch direction.
                float flight = (move.startupTicks + move.activeTicks / 2) * CombatMath.TickDuration;
                var delta = player.transform.position - transform.position;
                delta.y = 0;
                leapVelocity = attackDir * (Mathf.Clamp(delta.magnitude - .85f, 0, 2.5f) / flight);
                // Preserve the landing tick and clear 0.5 m at the apex.
                leapGravity = 8f * .75f / (flight * flight);
                vertical = leapGravity * flight * .5f;
            }
            SamplePose();
            startFoot = pose != null && pose.feet != null && pose.feet.Length > 0
                ? pose.feet[0].position : transform.position;
            prevHandPos = StrikingHandPosition();
            hitThisAttack.Clear();
            hitLog.Begin(nextAttackId++);
            TriggeredAttacks++;
            return true;
        }

        Vector3 StrikingHandPosition()
        {
            if (pose == null || pose.hands == null || pose.hands.Length < 2)
                return transform.position + transform.forward;
            if (currentMove?.strikeKind==StrikeKind.Bite)
                return pose.head.TransformPoint(0,.095f,.14f);
            int index = currentMove != null && currentMove.hand == StrikeHand.Right ? 1 : 0;
            return pose.hands[index].position;
        }

        void StepCombat()
        {
            switch (State)
            {
                case ZombieState.Attacking: StepAttack(); break;
                case ZombieState.HitStun:
                    if (--hitStunTicks <= 0 && !Injury.Broken) { State = ZombieState.Free; velocity = Vector3.zero; }
                    break;
            }
        }

        void StepAttack()
        {
            if (currentMove == null) { State = ZombieState.Free; return; }
            attackTick++;
            player?.Impact?.AttackTick(currentMove,attackTick,hitThisAttack.Count>0,false);
            // Correct aim only in the first half of an autonomous wind-up.
            // The leap always follows its launch vector.
            if (autonomous && currentMove.strikeKind != StrikeKind.JumpStrike
                && attackTick < currentMove.startupTicks / 2 && player && !player.IsDead)
            {
                var aim = player.transform.position - transform.position;
                aim.y = 0;
                if (aim.sqrMagnitude > .001f && LabNavigation.Clear(transform.position, player.transform.position))
                    transform.rotation = Quaternion.RotateTowards(transform.rotation,
                        Quaternion.LookRotation(aim), 70f * CombatMath.TickDuration);
            }
            if (attackTick >= currentMove.TotalTicks)
            {
                if (autonomous) Brain.Finish(this, hitThisAttack.Count == 0);
                currentMove = null;
                State = ZombieState.Free;
            }
        }

        // Resolve only after the controller has accepted or clipped this tick's motion.
        void SamplePose()
        {
            if (!pose) return;
            float extension=0;
            if (currentMove.strikeKind==StrikeKind.Bite)
            {
                extension=Mathf.Clamp01((attackTick-currentMove.startupTicks+4)/5f)*
                    Mathf.Clamp01((currentMove.TotalTicks-attackTick)/(float)currentMove.recoveryTicks);
                pose.BitePose(extension);
            }
            else pose.AnimateZombieAttack(currentMove,attackTick);
            pose.Injuries(Injury,false,extension,false);
        }

        void SampleContact()
        {
            SamplePose();
            if (CurrentPhase == MovePhase.Active)
            {
                var handNow = StrikingHandPosition();
                var chest = transform.position + Vector3.up * ChestHeight;
                rejections.Clear();
                var hits = CombatResolver.Resolve(this, chest, currentMove, prevHandPos, handNow,
                    attackTick, startFoot, hitLog, hitThisAttack, rejections);
                Debug.DrawLine(prevHandPos, handNow, Color.yellow, .06f);
                foreach (var hit in hits)
                    Debug.DrawLine(handNow, hit.Point, Color.red, .12f);
                if (rejections.Count > 0) LastRejection = rejections[0];
                prevHandPos = handNow;
            }
            else
            {
                prevHandPos = StrikingHandPosition();
            }
        }

        public void TakeHit(HitInfo hit) => Receive(hit,false,false);

        internal float Receive(HitInfo hit,bool critical,bool counter)
        {
            if (IsDead || hit.Damage<=0) return 0;
            CriticalReceived=critical && Injury.Broken;
            CounterReceived=counter && !CriticalReceived;
            float amount=DuelDamage.Amount(hit.Part,hit.Damage,CriticalReceived,CounterReceived);
            bool wasCrawling=Injury.Crawling;
            Injury.Apply(hit.Part,amount,hit.Stagger,CriticalReceived);
            if (!wasCrawling && Injury.Crawling)
            {
                capsule.height=.84f;
                capsule.center=Vector3.up*.42f;
            }
            vitals.Damage(amount);
            if (vitals.IsDead)
            {
                Action = "Dead";
                State = ZombieState.Dead;
                currentMove = null;
                velocity = Vector3.zero;

                pose?.Collapse(hit.Direction);
                return amount;
            }
            if (autonomous) Brain.Finish(this, true);
            Action = "HitStun";
            State = ZombieState.HitStun;
            currentMove = null;
            hitStunTicks = Injury.Broken ? Injury.Opening : DuelDamage.Stun(hit.Stagger,hit.Part);
            velocity = Injury.Broken ? Vector3.zero : MotionTree.Impulse(hit.Direction,hit.Stagger);
            pose?.Recoil(velocity,hitStunTicks);
            pose?.Injuries(Injury,false,0,true);
            return amount;
        }

        public void ResetZombie()
        {
            if (!isActiveAndEnabled || !capsule || !capsule.enabled) return;
            Injury.Reset();
            CriticalReceived=CounterReceived=false;
            capsule.enabled = false;
            capsule.height=standingHeight;
            capsule.center=standingCenter;
            transform.SetPositionAndRotation(spawn, spawnFacing);
            capsule.enabled = true;
            velocity = Vector3.zero;
            vertical = leapGravity = 0;
            Action = "Shamble";
            Brain.Reset(this);
            TriggeredAttacks = 0;
            LastRejection = "";
            hitLog.Begin(0);
            player = Object.FindAnyObjectByType<Survivor>();
            State = ZombieState.Free;
            currentMove = null;
            attackTick = hitStunTicks = 0;
            hitThisAttack.Clear();
            vitals?.Restore();
            capsule.Move(Vector3.down * .08f);
            pose?.Rest();
        }
    }
}
