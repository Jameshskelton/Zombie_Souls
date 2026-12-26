using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LastBlock
{
    public enum CombatState { Free, Attacking, Rolling, HitStun, Dead }

    [RequireComponent(typeof(CharacterController), typeof(Vitals))]
    public sealed class Survivor : MonoBehaviour, IDamageable
    {
        public OrbitRig cameraRig;
        public BodyPose pose;
        public MoveData[] moves;
        public TrainingDummy dummy;
        public Zombie zombie;
        public float walk = 3.4f, run = 6.4f, acceleration = 28, turn = 850;
        public float gravity = 21, jumpHeight = 1.05f, jumpCost = 12;
        public float rollCost = 24, rollDistance = 3.7f, sprintPerSecond = 14;
        public bool Paused { get; private set; }
        public string Action { get; private set; }
        public CombatState State { get; private set; } = CombatState.Free;
        public MovePhase CurrentPhase => State == CombatState.Attacking && currentMove != null
            ? currentMove.PhaseAt(attackTick) : MovePhase.Done;
        public int ActionTick => State switch
        {
            CombatState.Attacking => attackTick,
            CombatState.Rolling => rollTicks,
            CombatState.HitStun => hitStunTicks,
            _ => 0
        };
        public bool Rolling => State == CombatState.Rolling;
        public bool IsDead => State == CombatState.Dead;
        public BufferedAction BufferedInput => buffered;
        public HitLog HitLog => hitLog;
        public float LastReach => hitLog.LastReach;
        public string LastRejection { get; private set; } = "";
        public Transform LockedTarget { get; private set; }
        public bool LockOnActive => LockedTarget != null;
        public bool SlowMotion { get; private set; }
        public bool Invulnerable => Rolling && CombatMath.RollInvulnerableAt(rollTicks);
        public Vitals Vitals => vitals;
        public int RollTicks => rollTicks;
        CharacterController capsule;
        Vitals vitals;
        LabInput input;
        Vector3 spawn, velocity, heading;
        Quaternion facing;
        float vertical, tickAcc, rollTravelAccum, cycleCooldown;
        bool exhausted;
        Vector3 bufferedHeading;
        MoveData currentMove;
        int attackTick, nextAttackId = 1, hitStunTicks, rollTicks;
        Vector3 attackDir, startFoot, prevHandPos;
        readonly HashSet<Object> hitThisAttack = new HashSet<Object>();
        readonly HitLog hitLog = new HitLog();
        readonly List<string> rejections = new List<string>();
        BufferedAction buffered;
        int bufferTicksLeft, lastLightIndex;

        void Awake()
        {
            capsule = GetComponent<CharacterController>();
            vitals = GetComponent<Vitals>();
            spawn = transform.position;
            facing = transform.rotation;
            if (moves == null || moves.Length == 0) moves = FistMoves.Defaults();
            if (!dummy) dummy = Object.FindAnyObjectByType<TrainingDummy>();
            if (!zombie) zombie = Object.FindAnyObjectByType<Zombie>();
        }
        void OnEnable() => input = new LabInput();
        void Start() => Restart();
        void OnDisable()
        {
            SlowMotion = false;
            input?.Dispose();
            SetPause(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        void OnApplicationFocus(bool active)
        {
            if (!Application.isBatchMode && !active && isActiveAndEnabled) SetPause(true);
        }
        public void SetPause(bool value)
        {
            Paused = value;
            ApplyTimeScale();
            Cursor.lockState = value ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = value;
        }

        void ApplyTimeScale() => Time.timeScale = Paused ? 0 : SlowMotion ? .25f : 1;
        public void Restart()
        {
            SetPause(false);
            capsule.enabled = false;
            transform.SetPositionAndRotation(spawn, facing);
            capsule.enabled = true;
            velocity = Vector3.zero;
            vertical = 0;
            exhausted = false;
            State = CombatState.Free;
            currentMove = null;
            attackTick = hitStunTicks = rollTicks = 0;
            buffered = BufferedAction.None;
            bufferTicksLeft = 0;
            tickAcc = rollTravelAccum = cycleCooldown = 0;
            lastLightIndex = 0;
            hitLog.Begin(0);
            LastRejection = "";
            LockedTarget = null;
            SlowMotion = false;
            ApplyTimeScale();
            hitThisAttack.Clear();
            vitals?.Restore();
            capsule.Move(Vector3.down * .08f);
            cameraRig?.Snap();
            pose?.Rest();
            dummy ??= Object.FindAnyObjectByType<TrainingDummy>();
            dummy?.ResetDummy();
            if (!zombie) zombie = Object.FindAnyObjectByType<Zombie>();
            if (zombie && zombie.isActiveAndEnabled) zombie.ResetZombie();
            Action = "Idle";
        }
        void Update()
        {
            if (input == null || capsule == null || vitals == null) return;
            if (input.Reset.WasPressedThisFrame()) { Restart(); return; }
            if (input.Pause.WasPressedThisFrame()) { SetPause(!Paused); return; }
            if (Paused)
            {
                if (input.StepTick.WasPressedThisFrame())
                {
                    SimulateTick(Vector3.zero, false);
                }
                return;
            }
            if (input.SlowMotion.WasPressedThisFrame()) { SlowMotion = !SlowMotion; ApplyTimeScale(); }
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            if (!IsDead) HandleLockOn(dt);
            if (State != CombatState.Dead) HandleZombieCommands();
            Vector2 delta = input.Look.ReadValue<Vector2>();
            if (Gamepad.current != null)
                delta += Gamepad.current.rightStick.ReadValue() * (1050 * dt);
            cameraRig?.Aim(delta);
            if (LockedTarget != null)
            {
                var toTarget = LockedTarget.position - transform.position;
                toTarget.y = 0;
                if (toTarget.sqrMagnitude > .001f)
                    cameraRig?.AlignYaw(Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg, dt, 8f);
            }
            Vector2 axes = Vector2.ClampMagnitude(input.Move.ReadValue<Vector2>(), 1);
            Vector3 wish = Quaternion.Euler(0, cameraRig != null ? cameraRig.Yaw : 0, 0) * new Vector3(axes.x, 0, axes.y);
            bool moving = wish.sqrMagnitude > .001f;
            if (!IsDead) ReadCombatInput(wish, moving, capsule.isGrounded && vertical <= 0);
            int ticks = CombatMath.Advance(ref tickAcc, dt);
            for (int i = 0; i < ticks; i++)
            {
                SimulateTick(wish, input.Sprint.IsPressed());
            }
        }

        // Both actors advance once per simulation tick, including paused steps.
        void SimulateTick(Vector3 wish, bool sprintHeld)
        {
            const float dt = CombatMath.TickDuration;
            bool moving = wish.sqrMagnitude > .001f;
            bool grounded = capsule.isGrounded;
            if (grounded && vertical < 0) vertical = -3;
            vitals.Tick(dt);
            if (vitals.Stamina >= 15) exhausted = false;
            if (State == CombatState.Attacking && CurrentPhase == MovePhase.Startup && moving)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(AimDirection(wish, true)), turn * .35f * dt);
                attackDir = transform.forward;
            }
            StepCombat();
            if (grounded && State == CombatState.Free && vertical <= 0) ConsumeBuffer();

            if (buffered != BufferedAction.None && --bufferTicksLeft <= 0) ClearBuffer();
            Vector3 travel;
            float phase = 0;
            if (State == CombatState.Rolling)
            {
                phase = (float)rollTicks / CombatMath.RollTotalTicks;
                travel = Vector3.zero;
                Action = "Roll";
                pose?.Animate(rollTravelAccum / dt, false, phase, dt);
            }
            else if (State == CombatState.Attacking && currentMove != null)
            {
                travel = Vector3.zero;
                Action = currentMove.id;
                pose?.AnimateAttack(currentMove, attackTick);
            }
            else if (State == CombatState.HitStun)
            {
                travel = velocity * dt;
                Action = "HitStun";
                pose?.Animate(travel.magnitude / Mathf.Max(dt, 1e-4f), !grounded, 0, dt);
            }
            else if (State == CombatState.Dead)
            {
                travel = Vector3.zero;
                Action = "Dead";
                pose?.DeadPose();
            }
            else
            {
                bool sprint = grounded && vertical <= 0 && moving && sprintHeld && !exhausted;
                if (sprint && !vitals.Spend(sprintPerSecond * dt)) { sprint = false; exhausted = true; }
                velocity = Vector3.MoveTowards(velocity, wish * (sprint ? run : walk),
                    acceleration * (grounded ? 1 : .27f) * dt);
                if (moving)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation,
                        Quaternion.LookRotation(wish), turn * dt);
                travel = velocity * dt;
                Action = sprint ? "Sprint" : moving ? "Walk" : "Idle";
            }

            travel += heading * rollTravelAccum;
            rollTravelAccum = 0;
            travel.y = vertical * dt - .5f * gravity * dt * dt;
            vertical -= gravity * dt;
            // Follow short descending steps, without pulling a jump down to the floor.
            if (grounded && travel.y < 0)
            {
                var above = transform.position + new Vector3(travel.x, .1f, travel.z);
                if (Physics.Raycast(above, Vector3.down, out var floor, capsule.stepOffset + .1f, 1))
                    travel.y = Mathf.Min(travel.y, .09f - floor.distance);
            }
            var beforeMove = transform.position;
            var flags = capsule.Move(travel);
            if ((flags & CollisionFlags.Above) != 0) vertical = Mathf.Min(vertical, 0);
            if (!capsule.isGrounded && State == CombatState.Free && !Rolling) Action = vertical > 0 ? "Jump" : "Fall";
            var actual = (transform.position - beforeMove) / dt;
            actual.y = 0;
            if (State == CombatState.Free) pose?.Animate(actual.magnitude, !capsule.isGrounded, phase, dt);
            if (transform.position.y < -8) Restart();
            else if (zombie != null && zombie.isActiveAndEnabled) zombie.SimulateTick(this);
        }

        /// <summary>Nearest living damageable enemy (zombie first, then dummy)
        /// within lock range; null when none qualifies.</summary>
        static List<MonoBehaviour> LockCandidates()
        {
            var list = new List<MonoBehaviour>();
            foreach (var z in Object.FindObjectsByType<Zombie>())
                if (!z.IsDead) list.Add(z);
            var d = Object.FindAnyObjectByType<TrainingDummy>();
            if (d != null && !d.Down) list.Add(d);
            return list;
        }

        bool TargetIsDead(MonoBehaviour candidate) => candidate switch
        {
            Zombie z => z.IsDead,
            TrainingDummy d => d.Down,
            _ => false
        };

        void HandleLockOn(float dt)
        {
            if (input.LockOn.WasPressedThisFrame())
            {
                if (LockedTarget != null) LockedTarget = null;
                else
                {
                    var best = (MonoBehaviour)null;
                    float bestDist = 14f;
                    foreach (var c in LockCandidates())
                    {
                        float d = Vector3.Distance(transform.position, c.transform.position);
                        if (d < bestDist) { bestDist = d; best = c; }
                    }
                    LockedTarget = best != null ? best.transform : null;
                }
            }
            cycleCooldown = Mathf.Max(0, cycleCooldown - dt);
            var wheel = input.TargetCycle.ReadValue<Vector2>();
            if (LockedTarget != null && cycleCooldown <= 0 && Mathf.Abs(wheel.y) > .5f)
            {
                cycleCooldown = .25f;
                var candidates = LockCandidates();
                if (candidates.Count > 1)
                {
                    candidates.Sort((a, b) => Vector3.Distance(transform.position, a.transform.position)
                        .CompareTo(Vector3.Distance(transform.position, b.transform.position)));
                    int idx = candidates.FindIndex(c => c.transform == LockedTarget);
                    idx = (idx + (wheel.y > 0 ? 1 : -1) + candidates.Count) % candidates.Count;
                    LockedTarget = candidates[idx].transform;
                }
            }
            // Release on death, despawn or excessive range; movement is untouched.
            if (LockedTarget != null)
            {
                var owner = LockedTarget.GetComponent<IDamageable>() as MonoBehaviour;
                if (owner == null || TargetIsDead(owner)
                    || Vector3.Distance(transform.position, LockedTarget.position) > 16f)
                    LockedTarget = null;
            }
        }

        void HandleZombieCommands()
        {
            if (zombie == null || !zombie.isActiveAndEnabled) return;
            if (input.ToggleAI.WasPressedThisFrame()) zombie.SetAutonomous(!zombie.Autonomous);
            if (zombie.Autonomous) return;
            if (input.ZombieSweep.WasPressedThisFrame()) zombie.TriggerAttack(0);
            else if (input.ZombieSwipe.WasPressedThisFrame()) zombie.TriggerAttack(1);
            else if (input.ZombieOverhead.WasPressedThisFrame()) zombie.TriggerAttack(2);
            else if (input.ZombieJumpStrike.WasPressedThisFrame()) zombie.TriggerAttack(3);
        }

        Vector3 AimDirection(Vector3 wish, bool moving)
        {
            if (LockedTarget != null)
            {
                var to = LockedTarget.position - transform.position;
                to.y = 0;
                if (to.sqrMagnitude > .001f) return to.normalized;
            }
            return moving ? wish.normalized : transform.forward;
        }

        void ReadCombatInput(Vector3 wish, bool moving, bool grounded)
        {
            bool light = input.AttackLight.WasPressedThisFrame();
            bool heavy = input.AttackHeavy.WasPressedThisFrame();
            bool roll = input.Roll.WasPressedThisFrame();
            bool jump = input.Jump.WasPressedThisFrame();
            if (roll) bufferedHeading = moving ? wish.normalized : transform.forward;
            switch (State)
            {
                case CombatState.Free:
                    if (grounded && light) StartAttack(NextLight(), AimDirection(wish, moving));
                    else if (grounded && heavy) StartAttack(HeavyMove(), AimDirection(wish, moving));
                    else if (grounded && roll) StartRoll(moving ? wish.normalized : transform.forward);
                    else if (grounded && jump && vitals.Spend(jumpCost)) vertical = Mathf.Sqrt(2 * gravity * jumpHeight);
                    else if (!grounded && (light || heavy || roll || jump)) SetBuffer(light ? BufferedAction.Light
                        : heavy ? BufferedAction.Heavy : roll ? BufferedAction.Roll : BufferedAction.Jump);
                    break;
                case CombatState.Attacking:
                    if (grounded && roll && currentMove != null && currentMove.allowRollCancel
                        && CurrentPhase == MovePhase.Recovery
                        && (float)attackTick >= currentMove.startupTicks + currentMove.activeTicks
                            + currentMove.recoveryTicks * .6f)
                    {
                        StartRoll(moving ? wish.normalized : transform.forward);
                    }
                    else if (light) SetBuffer(BufferedAction.Light);
                    else if (heavy) SetBuffer(BufferedAction.Heavy);
                    else if (roll) SetBuffer(BufferedAction.Roll);
                    else if (jump) SetBuffer(BufferedAction.Jump);
                    break;
                case CombatState.Rolling:
                case CombatState.HitStun:
                    if (light) SetBuffer(BufferedAction.Light);
                    else if (heavy) SetBuffer(BufferedAction.Heavy);
                    else if (roll) SetBuffer(BufferedAction.Roll);
                    else if (jump) SetBuffer(BufferedAction.Jump);
                    break;
            }
        }

        MoveData NextLight()
        {
            return moves[lastLightIndex];
        }

        MoveData HeavyMove() => moves[moves.Length - 1];

        bool StartAttack(MoveData move, Vector3 dir)
        {
            if (move == null || State != CombatState.Free || !vitals.Spend(move.staminaCost)) return false;
            ClearBuffer();
            LastRejection = "";
            lastLightIndex = move == moves[0] && moves.Length > 1 ? 1 : 0;
            velocity = Vector3.zero;
            Action = move.id;
            currentMove = move;
            attackTick = 0;
            State = CombatState.Attacking;
            attackDir = dir.sqrMagnitude > .001f ? dir.normalized : transform.forward;
            transform.rotation = Quaternion.LookRotation(attackDir);
            pose?.AnimateAttack(currentMove, 0);
            startFoot = pose != null && pose.feet != null && pose.feet.Length > 0 ? pose.feet[0].position : transform.position;
            prevHandPos = StrikingHandPosition();
            hitThisAttack.Clear();
            hitLog.Begin(nextAttackId++);
            return true;
        }

        void StartRoll(Vector3 heading)
        {
            if (!vitals.Spend(rollCost)) return;
            ClearBuffer();
            lastLightIndex = 0;
            this.heading = heading;
            transform.rotation = Quaternion.LookRotation(heading);
            rollTicks = 0;
            rollTravelAccum = 0;
            currentMove = null;
            Action = "Roll";
            State = CombatState.Rolling;
            velocity = Vector3.zero;
        }

        Vector3 StrikingHandPosition()
        {
            if (pose == null || pose.hands == null || pose.hands.Length < 2) return transform.position + transform.forward;
            int index = currentMove != null && currentMove.hand == StrikeHand.Right ? 1 : 0;
            return pose.hands[index].position;
        }

        void SetBuffer(BufferedAction action)
        {
            buffered = action;
            bufferTicksLeft = CombatMath.BufferTicks;
        }

        void ClearBuffer()
        {
            buffered = BufferedAction.None;
            bufferTicksLeft = 0;
        }

        void ConsumeBuffer()
        {
            if (!capsule.isGrounded || vertical > 0 || buffered == BufferedAction.None || bufferTicksLeft <= 0 || State != CombatState.Free) return;
            var action = buffered;
            ClearBuffer();
            var wish = LockedTarget != null ? AimDirection(transform.forward, false) : transform.forward;
            switch (action)
            {
                case BufferedAction.Light: StartAttack(NextLight(), wish); break;
                case BufferedAction.Heavy: StartAttack(HeavyMove(), wish); break;
                case BufferedAction.Roll: StartRoll(bufferedHeading); break;
                case BufferedAction.Jump:
                    if (capsule.isGrounded && vitals.Spend(jumpCost))
                        vertical = Mathf.Sqrt(2 * gravity * jumpHeight);
                    break;
            }
        }

        void StepCombat()
        {

            switch (State)
            {
                case CombatState.Attacking: StepAttack(); break;
                case CombatState.Rolling: StepRoll(); break;
                case CombatState.HitStun:
                    if (--hitStunTicks <= 0)
                    {
                        velocity = Vector3.zero;
                        State = CombatState.Free;
                    }
                    break;
            }
        }

        void StepAttack()
        {
            if (currentMove == null) { State = CombatState.Free; return; }
            attackTick++;
            // Sample the matching pose before resolving contact.
            pose?.AnimateAttack(currentMove, attackTick);
            if (attackTick == currentMove.startupTicks)
                transform.rotation = Quaternion.LookRotation(attackDir); // facing commits at the cue
            if (CurrentPhase == MovePhase.Active)
            {
                var handNow = StrikingHandPosition();
                var chest = transform.position + Vector3.up * 1.3f;
                rejections.Clear();
                var hits = CombatResolver.Resolve(this, chest, currentMove, prevHandPos, handNow,
                    attackTick, startFoot, hitLog, hitThisAttack, rejections);
                Debug.DrawLine(prevHandPos, handNow, Color.cyan, .06f);
                foreach (var hit in hits)
                    Debug.DrawLine(handNow, hit.Point, Color.red, .12f);
                if (rejections.Count > 0) LastRejection = rejections[0];
                prevHandPos = handNow;
            }
            else
            {
                prevHandPos = StrikingHandPosition();
            }
            if (attackTick >= currentMove.TotalTicks)
            {
                currentMove = null;
                State = CombatState.Free;
            }
        }

        void StepRoll()
        {
            rollTicks++;
            rollTravelAccum += rollDistance * (CombatMath.RollFraction(rollTicks) - CombatMath.RollFraction(rollTicks - 1));
            if (rollTicks >= CombatMath.RollTotalTicks)
            {
                State = CombatState.Free;
            }
        }

        public void TakeHit(HitInfo hit)
        {
            if (Invulnerable || IsDead) return;
            lastLightIndex = 0;
            vitals.Damage(hit.Damage);
            ClearBuffer();
            if (vitals.IsDead)
            {
                LockedTarget = null;
                Action = "Dead";
                State = CombatState.Dead;
                currentMove = null;
                velocity = Vector3.zero;
                pose?.DeadPose();
                return;
            }
            Action = "HitStun";
            State = CombatState.HitStun;
            currentMove = null;
            hitStunTicks = hit.Stagger ? 20 : 12;
            velocity = hit.Direction * (hit.Stagger ? 4.5f : 3f);
        }


    }
}
