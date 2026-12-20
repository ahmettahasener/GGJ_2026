using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Yanki.Core;

namespace Yanki.Scenario
{
    /// <summary>
    /// Runs the current day's DayScript. Nested IEnumerators are stepped manually so an
    /// exception inside a script is logged and the day falls through to bed time instead
    /// of freezing the game (rule 4).
    /// </summary>
    public class DayScenarioDirector : MonoBehaviour
    {
        [SerializeField] private bool logSteps = true;

        private Coroutine runner;
        private DayScript current;

        public bool IsRunning => runner != null;
        public DayScript Current => current;

        private void Awake()
        {
            Game.Register(this);
        }

        public void RunDay(int day)
        {
            StopDay();
            // A debug scenario replaces the first day's script once.
            string sequence = SessionBoot.TakeSequence();
            current = !string.IsNullOrEmpty(sequence) ? new DebugSequenceScript(sequence, day) : DayScriptRegistry.Create(day);
            if (current == null)
            {
                Debug.LogWarning($"[Scenario] No script for day {day}; going straight to bed time.");
                return;
            }

            current.Bind(this);
            // Every morning starts behind the shut radio-room door: what is on the other side is
            // not known until the player opens it.
            if (day >= 2) global::Yanki.World.Door.Find("radio")?.SetOpenImmediate(false);
            // The sheriff's car is only in the yard on the days that put it there (the drive-in on
            // day four, parked on five and ten). A run resumed from a later morning never inherits
            // it from the scene, where it waits parked for the opening ride.
            if (day >= 2)
            {
                CarIntroSequence car = FindFirstObjectByType<CarIntroSequence>();
                if (car != null) car.ShowParked(false);
            }
            runner = StartCoroutine(Execute(current.Run(), current));
        }

        public void StopDay()
        {
            if (runner != null) StopCoroutine(runner);
            runner = null;
            current = null;
        }

        private IEnumerator Execute(IEnumerator root, DayScript script)
        {
            if (logSteps) Debug.Log($"[Scenario] Day {script.Day} started ({script.GetType().Name}).");

            var stack = new Stack<IEnumerator>();
            stack.Push(root);

            while (stack.Count > 0)
            {
                IEnumerator top = stack.Peek();
                bool moved;
                object yielded = null;

                try
                {
                    moved = top.MoveNext();
                    if (moved) yielded = top.Current;
                }
                catch (Exception exception)
                {
                    Debug.LogError($"[Scenario] Day {script.Day} script failed, falling back to bed time.\n{exception}");
                    break;
                }

                if (!moved)
                {
                    stack.Pop();
                    continue;
                }

                if (yielded is IEnumerator nested)
                {
                    stack.Push(nested);
                    continue;
                }

                yield return yielded;
            }

            if (logSteps) Debug.Log($"[Scenario] Day {script.Day} finished.");
            runner = null;
            current = null;

            if (Game.Flow != null && Game.Flow.Phase == GamePhase.Day) Game.Flow.EnterBedTime();
        }
    }
}
