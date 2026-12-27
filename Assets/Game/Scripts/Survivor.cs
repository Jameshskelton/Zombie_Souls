using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LastBlock
{
    public enum CombatState { Free, Attacking, Rolling, HitStun, Dead, Backstep }

    [RequireComponent(typeof(CharacterController), typeof(Vitals))]
    public sealed class Survivor : MonoBehaviour, IDamageable
    {
        public OrbitRig cameraRig;
        public BodyPose pose;
        public MoveData[] moves;
        public bool vibration=true;
        public CombatImpact Impact { get; private set; }
        public LabWeapons Weapons { get; private set; }
        bool blockedSwing,lowStrike,bufferLow;
        public int CounterWindow {get;private set;}
        public bool CounterAttack {get;private set;}
        Zombie counterTarget,evaded;
        int evadedAttack;
        public bool CanCounter(Zombie target) => CounterAttack && counterTarget==target && target && !target.IsDead;

        internal void Evade(Zombie source,int attackId)
        {
            if (!Invulnerable || !DuelDamage.Perfect(rollTicks) || source.IsDead ||
                (evaded==source && evadedAttack==attackId)) return;
            evaded=counterTarget=source;
            evadedAttack=attackId;
            CounterWindow=DuelDamage.CounterTicks;
        }

        void ClearCounter()
        {
            CounterWindow=0;
            CounterAttack=false;
            counterTarget=null;
        }
        Vector3 previousAxis;
        MoveData[] EquippedMoves => Weapons?.Current.moves ?? moves;
        public TrainingDummy dummy;
        public Zombie zombie;
        public float walk = 3.4f, run = 6.4f, acceleration = 28, turn = 850;
        public float gravity = 21, jumpHeight = 1.05f, jumpCost = 12;
        public float rollCost = 24, rollDistance = 3.7f, sprintPerSecond = 14;
        [Header("Movement and targeting")]
        [Min(0)] public float backstepDistance = 1.65f, backstepCost = 14;
        [Min(1)] public float braking = 34, airControl = 8;
        [Min(1)] public float descentMultiplier = 1.32f;
        [Min(0)] public float sprintCarry = .65f, obstructionGrace = .65f;
        public float LastInputDelayMs { get; private set; } = -1;
        public bool Sprinting => sprinting;
        public bool Paused { get; private set; }
        public string Action { get; private set; }
        public CombatState State { get; private set; } = CombatState.Free;
        public MovePhase CurrentPhase => State == CombatState.Attacking && currentMove != null
            ? currentMove.PhaseAt(attackTick) : MovePhase.Done;
        public int ActionTick => State switch
        {
            CombatState.Attacking => attackTick,
            CombatState.Rolling => rollTicks,
            CombatState.Backstep => stepTick,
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
        bool exhausted, sprinting;
        int stepTick;
        float blockedTime, carrySpeed;
        double movementRequest = -1;
        Vector3 lastStep, pendingMove;
        Camera view;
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
            if (cameraRig) view = cameraRig.GetComponent<Camera>();
            vitals = GetComponent<Vitals>();
            spawn = transform.position;
            facing = transform.rotation;
            if (moves == null || moves.Length == 0) moves = FistMoves.Defaults();
            if (!dummy) dummy = Object.FindAnyObjectByType<TrainingDummy>();
            if (!zombie) zombie = Object.FindAnyObjectByType<Zombie>();
        }
        void OnDestroy() { Impact?.Dispose(); Weapons?.Dispose(); }

        void OnEnable() => input = new LabInput();
        void Start() => Restart();
        void OnDisable()
        {
            SlowMotion = false;
            input?.Dispose();
            SetPause(false);
            Impact?.Pause(true);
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
            Impact?.Pause(value);
            if (value) { pendingMove = Vector3.zero; movementRequest = -1; }
            ApplyTimeScale();
            Cursor.lockState = value ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = value;
        }

        void ApplyTimeScale() => Time.timeScale = Paused ? 0 : SlowMotion ? .25f : 1;
        public void Restart()
        {
            SetPause(false);
            ClearCounter();
            evaded=null;
            evadedAttack=0;
            capsule.enabled = false;
            transform.SetPositionAndRotation(spawn, facing);
            capsule.enabled = true;
            velocity = Vector3.zero;
            vertical = 0;
            exhausted = sprinting = false;
            stepTick = 0;
            blockedTime = carrySpeed = 0;
            lastStep = pendingMove = Vector3.zero;
            movementRequest = LastInputDelayMs = -1;
            State = CombatState.Free;
            currentMove = null;
            attackTick = hitStunTicks = rollTicks = 0;
            bufferLow=false;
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
            if (pose && pose.hips)
            {
                Weapons ??= new LabWeapons(this);
                Weapons.Reset(spawn,facing);
                Impact ??= new CombatImpact(this);
                Impact.Reset();
            }
            dummy ??= Object.FindAnyObjectByType<TrainingDummy>();
            dummy?.ResetDummy();
            if (!zombie) zombie = Object.FindAnyObjectByType<Zombie>();
            if (zombie && zombie.isActiveAndEnabled) zombie.ResetZombie();
            Action = "Idle";
        }
        void LateUpdate()
        {
            if (!Paused) Impact?.Present(Time.deltaTime);
        }

        void Update()
        {
            if (input == null || capsule == null || vitals == null) return;
            if (pose && input.ToggleSkin.WasPressedThisFrame())
            {
                pose.SetDebug(!pose.DebugModel);
                if (zombie && zombie.pose) zombie.pose.SetDebug(pose.DebugModel);
            }
            if (cameraRig && input.Diagnostics.WasPressedThisFrame()) cameraRig.Diagnostics = !cameraRig.Diagnostics;
            if (input.Reset.WasPressedThisFrame()) { Restart(); return; }
            if (input.Pause.WasPressedThisFrame()) { SetPause(!Paused); return; }
            if (Paused)
            {
                if (input.StepTick.WasPressedThisFrame())
                {
                    SimulateTick(Vector3.zero, false);
                    cameraRig?.RefreshPaused();
                }
                return;
            }
            if (input.SlowMotion.WasPressedThisFrame()) { SlowMotion = !SlowMotion; ApplyTimeScale(); }
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            if (!IsDead) HandleLockOn(dt);
            if (State != CombatState.Dead && !(Impact?.Remaining>0)) HandleZombieCommands();
            Vector2 delta = input.Look.ReadValue<Vector2>();
            cameraRig?.Aim(delta);
            if (Gamepad.current != null && cameraRig)
                cameraRig.Aim(Gamepad.current.rightStick.ReadValue() * (136.5f * dt / Mathf.Max(.02f,cameraRig.sensitivity)));
            if (input.Recenter.WasPressedThisFrame()) cameraRig?.Center();
            if (LockedTarget != null)
            {
                var toTarget = LockedTarget.position - transform.position;
                toTarget.y = 0;
                if (toTarget.sqrMagnitude > .001f)
                    cameraRig?.AlignYaw(Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg, dt, 8f);
            }
            Vector2 axes = Vector2.ClampMagnitude(input.Move.ReadValue<Vector2>(), 1);
            Vector3 wish = Quaternion.Euler(0, cameraRig != null ? cameraRig.Yaw : 0, 0) * new Vector3(axes.x, 0, axes.y);
            // Keep a short movement tap if this render frame has no simulation tick.
            int ticks = CombatMath.Advance(ref tickAcc, dt);
            if (wish.sqrMagnitude > .001f && State == CombatState.Free) pendingMove = wish;
            if (ticks > 0 && wish.sqrMagnitude <= .001f) wish = pendingMove;
            bool moving = wish.sqrMagnitude > .001f;
            if ((!moving && pendingMove.sqrMagnitude <= .001f) || State != CombatState.Free) movementRequest = -1;
            else if (velocity.sqrMagnitude < .001f && movementRequest < 0)
                movementRequest = Time.realtimeSinceStartupAsDouble;
            if (!IsDead) ReadCombatInput(wish, moving, capsule.isGrounded && vertical <= 0);
            if (ticks > 0 || State != CombatState.Free) pendingMove = Vector3.zero;
            for (int i = 0; i < ticks; i++)
            {
                SimulateTick(wish, input.Sprint.IsPressed());
            }
            cameraRig?.Follow(MotionMath.CameraOffset(lastStep,tickAcc),sprinting,
                moving && State == CombatState.Free && !IsDead, LockOnActive, dt);
        }

        // Both actors advance once per simulation tick, including paused steps.
        void SimulateTick(Vector3 wish, bool sprintHeld)
        {
            // Both actors, stamina and buffered input share this pause. Render
            // feedback and input polling continue without changing timeScale.
            if (Impact!=null && Impact.HoldTick()) return;
            if (CounterWindow>0 && (!counterTarget || counterTarget.IsDead || --CounterWindow==0)) ClearCounter();
            const float dt = CombatMath.TickDuration;
            bool moving = wish.sqrMagnitude > .001f;
            bool grounded = capsule.isGrounded;
            if (grounded && vertical < 0) vertical = -3;
            vitals.Tick(dt);
            if (vitals.Stamina >= 15) exhausted = false;
            if (State == CombatState.Attacking && CurrentPhase == MovePhase.Startup && moving)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(AimDirection(wish, true)), turn * .35f * (currentMove.swing==Swing.Punch ? 1 : currentMove.tracking) * dt);
                attackDir = transform.forward;
            }
            if (State != CombatState.Free) sprinting = false;
            if (Weapons!=null && Weapons.Tick(grounded && vertical<=0 && !moving && State==CombatState.Free))
                lastLightIndex=0;
            StepCombat();
            if (grounded && State == CombatState.Free && vertical <= 0) ConsumeBuffer();

            if (buffered != BufferedAction.None && --bufferTicksLeft <= 0) ClearBuffer();
            Vector3 travel;
            float phase = 0;
            bool stepping = State == CombatState.Backstep;
            if (stepping)
            {
                travel = heading * backstepDistance *
                    (MotionMath.StepFraction(stepTick + 1) - MotionMath.StepFraction(stepTick));
                if (++stepTick >= MotionMath.StepTicks) State = CombatState.Free;
            }
            else if (State == CombatState.Rolling)
            {
                phase = (float)rollTicks / CombatMath.RollTotalTicks;
                travel = Vector3.zero;
                Action = "Roll";
                pose?.Animate(rollTravelAccum / dt, false, phase, dt);
            }
            else if (State == CombatState.Attacking && currentMove != null)
            {
                // Coast during startup only. No extra hit frames or damage.
                travel = attackDir * (carrySpeed * dt);
                carrySpeed = Mathf.MoveTowards(carrySpeed,0,braking * dt);
                if (CurrentPhase != MovePhase.Startup) { carrySpeed = 0; travel = Vector3.zero; }
                Action = currentMove.id;
                travel += transform.forward * (MotionTree.Root(currentMove,attackTick) - MotionTree.Root(currentMove,attackTick-1));
            }
            else if (State == CombatState.HitStun)
            {
                travel = velocity * dt;
                Action = "HitStun";
                pose?.Recoil(velocity,hitStunTicks);
                velocity *= 1 - MotionMath.Damp(6f,dt);
            }
            else if (State == CombatState.Dead)
            {
                travel = Vector3.zero;
                Action = "Dead";
            }
            else
            {
                bool sprint = grounded && vertical <= 0 && moving && sprintHeld && !exhausted;
                if (sprint && !vitals.Spend(sprintPerSecond * dt)) { sprint = false; exhausted = true; }
                sprinting = sprint;
                bool inAir = !grounded || vertical > 0;
                float rate = inAir ? airControl : (!moving || Vector3.Dot(velocity,wish)<0 ? braking : acceleration);
                float speed = inAir ? Mathf.Max(walk,velocity.magnitude) : sprint ? run : walk;
                velocity = Vector3.MoveTowards(velocity, wish * speed, rate * dt);
                if (moving || LockOnActive)
                {
                    var desired = Quaternion.LookRotation(AimDirection(wish,moving));
                    float angle = Quaternion.Angle(transform.rotation,desired);
                    float amount = Mathf.Min(turn * dt, angle * MotionMath.Damp(24,dt));
                    transform.rotation = Quaternion.RotateTowards(transform.rotation,desired,amount);
                }
                travel = velocity * dt;
                Action = sprint ? "Sprint" : moving ? "Walk" : "Idle";
            }

            travel += heading * rollTravelAccum;
            rollTravelAccum = 0;
            float fall = vertical < 0 && !grounded ? gravity * descentMultiplier : gravity;
            travel.y = vertical * dt - .5f * fall * dt * dt;
            vertical -= fall * dt;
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
            lastStep = transform.position - beforeMove;
            var actual = lastStep / dt;
            actual.y = 0;
            if (State == CombatState.Free && movementRequest >= 0 && actual.sqrMagnitude > .001f)
            {
                LastInputDelayMs = (float)((Time.realtimeSinceStartupAsDouble - movementRequest)*1000);
                movementRequest = -1;
            }
            if (stepping && State == CombatState.Free) Action = "Idle";
            if (State == CombatState.Free || stepping)
                pose?.Locomotion(transform.InverseTransformDirection(actual), !capsule.isGrounded,
                    LockOnActive || stepping, stepping, dt, LockedTarget);
            if (State == CombatState.Attacking && attackTick > 0) SampleContact();
            if (transform.position.y < -8) Restart();
            else if (zombie != null && zombie.isActiveAndEnabled) zombie.SimulateTick(this);
        }

        void HandleLockOn(float dt)
        {
            if (!view && cameraRig) view = cameraRig.GetComponent<Camera>();
            if (input.LockOn.WasPressedThisFrame())
            {
                LockedTarget = LockedTarget ? null : DuelTargeting.Select(transform,view,null,0);
                blockedTime = cycleCooldown = 0;
            }
            if (!LockedTarget) return;
            cycleCooldown = Mathf.Max(0,cycleCooldown-dt);
            float wheel = input.TargetCycle.ReadValue<Vector2>().y;
            if (cycleCooldown <= 0 && Mathf.Abs(wheel) > .01f)
            {
                cycleCooldown = .18f;
                var next = DuelTargeting.Select(transform,view,LockedTarget,wheel > 0 ? 1 : -1);
                if (next) { LockedTarget = next; blockedTime = 0; }
            }
            var owner = LockedTarget.GetComponent<IDamageable>();
            bool blocked = DuelTargeting.Blocked(transform,LockedTarget);
            blockedTime = blocked ? blockedTime + dt : 0;
            if (owner == null || !LockedTarget.gameObject.activeInHierarchy || owner.Vitals.IsDead
                || Vector3.Distance(transform.position,LockedTarget.position)>16f
                || (blocked && blockedTime >= obstructionGrace))
                LockedTarget = null;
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
            if (State==CombatState.Free && grounded && Weapons!=null && Weapons.Read(input))
            {
                lastLightIndex=0;
                ClearBuffer();
            }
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
                    else if (grounded && input.Backstep.WasPressedThisFrame()) StartBackstep(wish,moving);
                    else if (grounded && jump && vitals.Spend(jumpCost)) vertical = MotionMath.JumpVelocity(gravity,jumpHeight);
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
                case CombatState.Backstep:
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
            return EquippedMoves[lastLightIndex];
        }

        MoveData HeavyMove() => EquippedMoves[EquippedMoves.Length - 1];

        bool StartAttack(MoveData move, Vector3 dir)
        {
            if (move == null || State != CombatState.Free || !vitals.Spend(move.staminaCost)) return false;
            lowStrike=input.LowStrike.IsPressed() || bufferLow;
            ClearBuffer();
            LastRejection = "";
            var set=EquippedMoves;
            CounterAttack=CounterWindow>0 && move!=set[set.Length-1] && counterTarget && !counterTarget.IsDead;
            CounterWindow=0;
            lastLightIndex = move==set[set.Length-1] ? 0 : Melee.Next(lastLightIndex,set.Length);
            Weapons?.Cancel();
            blockedSwing=false;
            carrySpeed = sprinting ? Mathf.Max(0,Vector3.Dot(velocity,dir.normalized)) * sprintCarry : 0;
            sprinting = false;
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
            previousAxis = pose ? pose.hands[1].forward : transform.forward;
            hitThisAttack.Clear();
            hitLog.Begin(nextAttackId++);
            return true;
        }

        void StartBackstep(Vector3 wish, bool moving)
        {
            if (!vitals.Spend(backstepCost)) return;
            ClearBuffer();
            lastLightIndex = stepTick = 0;
            heading = moving ? wish.normalized : -AimDirection(Vector3.zero,false);
            velocity = Vector3.zero;
            sprinting = false;
            State = CombatState.Backstep;
            Action = "Backstep";
        }

        void StartRoll(Vector3 heading)
        {
            if (!vitals.Spend(rollCost)) return;
            ClearBuffer();
            lastLightIndex = 0;
            sprinting = false;
            this.heading = heading;
            transform.rotation = Quaternion.LookRotation(heading);
            CounterAttack=false;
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
            bufferLow=input.LowStrike.IsPressed();
            buffered = action;
            bufferTicksLeft = CombatMath.BufferTicks;
        }

        void ClearBuffer()
        {
            buffered = BufferedAction.None;
            bufferTicksLeft = 0;
            bufferLow=false;
        }

        void ConsumeBuffer()
        {
            if (!capsule.isGrounded || vertical > 0 || buffered == BufferedAction.None || bufferTicksLeft <= 0 || State != CombatState.Free) return;
            var action = buffered;
            bool low=bufferLow;
            ClearBuffer();
            bufferLow=low;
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
            bufferLow=false;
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
            Impact?.AttackTick(currentMove,attackTick,hitThisAttack.Count>0,blockedSwing);
            if (attackTick == currentMove.startupTicks)
                transform.rotation = Quaternion.LookRotation(attackDir); // facing commits at the cue
            if (attackTick >= currentMove.TotalTicks)
            {
                CounterAttack=false;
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

        // Resolve only after the controller has accepted or clipped this tick's motion.
        void SampleContact()
        {
            pose?.AnimateAttack(currentMove,attackTick);
            if (lowStrike) pose?.LowStrike(currentMove,attackTick,Weapons?.Current.kind==WeaponKind.Spear ? 17 : 35);
            if (currentMove.swing!=Swing.Punch)
            {
                SampleWeapon();
                return;
            }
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
        }

        void SampleWeapon()
        {
            var weapon=Weapons.Current;
            var hand=pose.hands[1];
            var axis=hand.forward;
            if (!blockedSwing && CurrentPhase==MovePhase.Active)
            {
                var chest=transform.position+Vector3.up*1.3f;
                var oldTip=prevHandPos+previousAxis*weapon.length;
                var tip=hand.position+axis*weapon.length;
                var origin=hand.position+axis*weapon.start;
                if (WeaponSweep.Blocked(chest,prevHandPos,hand.position,oldTip,tip,currentMove.fistRadius))
                {
                    blockedSwing=true;
                    LastRejection="Weapon stopped by cover";
                }
                else
                {
                    rejections.Clear();
                    CombatResolver.ResolveSurface(this,chest,currentMove,prevHandPos+previousAxis*weapon.start,
                        origin,oldTip,tip,attackTick,startFoot,hitLog,hitThisAttack,rejections);
                    if (rejections.Count>0) LastRejection=rejections[0];
                    Debug.DrawLine(origin,tip,Color.cyan,.08f);
                }
            }
            previousAxis=axis;
            prevHandPos=hand.position;
        }

        public void TakeHit(HitInfo hit)
        {
            if (Invulnerable || IsDead) return;
            Weapons?.Cancel();
            ClearCounter();
            lastLightIndex = 0;
            sprinting = false;
            carrySpeed = 0;
            vitals.Damage(hit.Damage);
            ClearBuffer();
            if (vitals.IsDead)
            {
                LockedTarget = null;
                Action = "Dead";
                State = CombatState.Dead;
                currentMove = null;
                velocity = Vector3.zero;
                pose?.Collapse(hit.Direction);
                return;
            }
            Action = "HitStun";
            State = CombatState.HitStun;
            currentMove = null;
            hitStunTicks = hit.Stagger ? 20 : 12;
            velocity = MotionTree.Impulse(hit.Direction,hit.Stagger);
            pose?.Recoil(velocity,hitStunTicks);
        }


    }
}
