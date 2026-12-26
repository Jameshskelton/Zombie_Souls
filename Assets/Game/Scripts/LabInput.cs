using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LastBlock
{
    public sealed class LabInput : IDisposable
    {
        readonly InputActionMap map = new InputActionMap("Survivor");
        public readonly InputAction Move, Look, Sprint, Roll, Jump, Reset, Pause;
        public readonly InputAction AttackLight, AttackHeavy;
        public readonly InputAction LockOn, TargetCycle, SlowMotion, StepTick;
        public readonly InputAction ToggleAI, ZombieSweep, ZombieSwipe, ZombieOverhead, ZombieJumpStrike;
        public LabInput()
        {
            Move = map.AddAction("Move", InputActionType.Value);
            Move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            Move.AddBinding("<Gamepad>/leftStick");
            Look = map.AddAction("Look", InputActionType.Value, "<Mouse>/delta");
            Sprint = Button("Sprint", "leftShift", "leftStickPress");
            Roll = Button("Roll", "space", "buttonEast");
            Jump = Button("Jump", "f", "buttonSouth");
            Reset = Button("Reset", "r", "select");
            Pause = Button("Pause", "escape", "start");
            AttackLight = MouseButton("AttackLight", "<Mouse>/leftButton", "buttonWest");
            AttackHeavy = MouseButton("AttackHeavy", "<Mouse>/rightButton", "buttonNorth");
            LockOn = Button("LockOn", "q", "rightStickPress");
            TargetCycle = map.AddAction("TargetCycle", InputActionType.Value, "<Mouse>/scroll");
            SlowMotion = Button("SlowMotion", "m", "leftShoulder");
            StepTick = Button("StepTick", "n", "buttonSouth");
            ToggleAI = Button("ToggleAI", "t", "rightShoulder");
            ZombieSweep = Button("ZombieSweep", "z", "dpadDown");
            ZombieSwipe = Button("ZombieSwipe", "x", "dpadLeft");
            ZombieOverhead = Button("ZombieOverhead", "c", "dpadRight");
            ZombieJumpStrike = Button("ZombieJumpStrike", "v", "dpadUp");
            map.Enable();
        }
        InputAction Button(string name, string key, string pad)
        {
            var action = map.AddAction(name, InputActionType.Button, "<Keyboard>/" + key);
            action.AddBinding("<Gamepad>/" + pad);
            return action;
        }
        InputAction MouseButton(string name, string mousePath, string pad)
        {
            var action = map.AddAction(name, InputActionType.Button, mousePath);
            action.AddBinding("<Gamepad>/" + pad);
            return action;
        }
        public void Dispose() => map.Dispose();
    }
}
