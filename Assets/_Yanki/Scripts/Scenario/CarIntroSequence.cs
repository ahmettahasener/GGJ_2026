using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Yanki.Atmosphere;
using Yanki.Core;
using Yanki.Player;

namespace Yanki.Scenario
{
    /// <summary>
    /// Day 1 opening: the player rides in the sheriff's passenger seat up the mountain road.
    /// Only looking around is allowed. The sheriff talks on the way; the car slows down if he
    /// is not done before the tower comes into view. On arrival the screen fades and the player
    /// wakes up in the radio room.
    /// </summary>
    public class CarIntroSequence : MonoBehaviour
    {
        private static readonly string[] RideKeys = { "day1.car.road", "day1.car.thomas", "day1.car.echo", "day1.car.rules" };
        private const string ArrivalKey = "day1.car.arrival";
        private const string SheriffId = "sheriff";

        [Header("Car")]
        [SerializeField] private Transform car;
        [SerializeField] private Transform body;
        [SerializeField] private Transform passengerSeat;
        [SerializeField] private Transform[] wheels;
        [SerializeField] private float wheelRadius = 0.38f;
        [SerializeField] private float wheelBase = 2.9f;

        [Header("Path (world points from far end to the yard, evenly spaced)")]
        [SerializeField] private Vector3[] path;
        [SerializeField] private LayerMask groundMask = ~0;
        [Tooltip("Where along the road the ride starts (0 = far end). 0.4 keeps the last 60%.")]
        [SerializeField, Range(0f, 0.9f)] private float startFraction = 0.4f;

        [Header("Driving")]
        [SerializeField] private float cruiseSpeed = 9f;
        [SerializeField] private float waitingSpeed = 2.5f;
        [SerializeField] private float slowDownDistance = 140f;
        [SerializeField] private float arrivalTalkDistance = 45f;
        [SerializeField] private float acceleration = 2.5f;
        [SerializeField] private float bumpiness = 0.025f;

        [Header("Cab")]
        [Tooltip("The rotating part of the steering wheel (spins around its local Y).")]
        [SerializeField] private Transform steeringWheel;
        [SerializeField] private CarEngineAudio engine;
        [SerializeField] private float steeringRatio = 16f;
        [SerializeField] private float maxSteeringAngle = 120f;

        [Header("Weather")]
        [Tooltip("The ride happens in a storm; it eases off a while after the player is in the tower.")]
        [SerializeField] private WeatherKind rideWeather = WeatherKind.Storm;
        [SerializeField] private float stormPassDelay = 40f;
        [SerializeField] private float stormPassSeconds = 150f;
        [Tooltip("Grey storm morning: dark enough for headlights, light enough to see the forest.")]
        [SerializeField] private float rideHour = 9.3f;

        [Header("Skip")]
        [Tooltip("Hold Tab this long to skip the ride.")]
        [SerializeField] private float skipHoldSeconds = 1f;
        [SerializeField] private CanvasGroup skipHint;
        [SerializeField] private Image skipFill;

        [Header("After arrival")]
        [SerializeField] private Transform wakeSpot;
        [SerializeField] private float wakeHour = 10.5f;
        [SerializeField] private bool prepareOnStart = true;

        private float distance;
        private float speed;
        private float totalLength;
        private bool rideTalkDone;
        private bool arrived;
        private PlayerMotor rider;
        private Transform riderOriginalParent;
        private CharacterController riderController;
        private Quaternion steeringRest;
        private float steeringAngle;
        private float lastYaw;
        private float lastSpeed;
        private float startDistance;
        private float skipHeld;
        private bool rideDone;

        public bool IsPrepared { get; private set; }
        public bool HasPlayed { get; private set; }

        private void Start()
        {
            totalLength = path != null && path.Length > 1 ? PathLength() : 0f;
            if (!prepareOnStart) return;
            int day = Game.World != null ? Game.World.day : 1;
            if (day == 1) Prepare();
        }

        /// <summary>Puts the player in the passenger seat (called before the first fade-in).</summary>
        public void Prepare()
        {
            if (IsPrepared || car == null || path == null || path.Length < 2) return;
            rider = Game.Player != null ? Game.Player : FindFirstObjectByType<PlayerMotor>();
            if (rider == null) return;

            if (totalLength <= 0f) totalLength = PathLength();
            startDistance = totalLength * startFraction;
            distance = startDistance;
            speed = cruiseSpeed;
            PlaceCar(distance);
            lastYaw = car.eulerAngles.y;
            if (steeringWheel != null) steeringRest = steeringWheel.localRotation;
            HoldRideWeather();
            if (engine != null)
            {
                engine.SetOutside(false);
                engine.SetRunning(true);
                engine.SetDrive(speed, 0.3f);
            }

            riderController = rider.GetComponent<CharacterController>();
            if (riderController != null) riderController.enabled = false;
            riderOriginalParent = rider.transform.parent;
            rider.AddLock(this, PlayerLock.Move);
            rider.transform.SetParent(passengerSeat, false);
            rider.transform.localPosition = Vector3.zero;
            rider.transform.localRotation = Quaternion.identity;
            rider.SetPitch(4f);
            // A passenger turns their head, not their whole body: out of the side window at most.
            rider.LimitLook(105f, 55f);
            IsPrepared = true;
        }

        /// <summary>The car body (parked or driving); null if not built.</summary>
        public Transform Car => car;

        /// <summary>Shows (or hides) the sheriff's car parked in the yard, engine off, nobody at the wheel.</summary>
        public void ShowParked(bool visible)
        {
            if (car == null) return;
            if (visible && path != null && path.Length >= 2)
            {
                if (totalLength <= 0f) totalLength = PathLength();
                speed = 0f;
                facingOut = false;
                PlaceCar(totalLength);
                if (engine != null) engine.SetRunning(false);
            }
            car.gameObject.SetActive(visible);
            if (visible) SetDriverVisible(false);
        }

        /// <summary>The sheriff at the wheel (the driving model; the walking one is a cast member).</summary>
        public void SetDriverVisible(bool visible)
        {
            if (car == null) return;
            foreach (DriverPose driver in car.GetComponentsInChildren<DriverPose>(true)) driver.gameObject.SetActive(visible);
            Transform placeholder = FindDeep(car, "Sheriff_Placeholder");
            if (placeholder != null) placeholder.gameObject.SetActive(visible);
        }

        private static Transform FindDeep(Transform root, string childName)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == childName) return t;
            return null;
        }

        /// <summary>
        /// Later visits: the truck comes up the road out of the snow, headlights first, engine
        /// heard from the tower, and parks in the yard. The sheriff is at the wheel.
        /// </summary>
        public IEnumerator DriveIn(float fromMetres = 140f)
        {
            if (car == null || path == null || path.Length < 2) yield break;
            if (totalLength <= 0f) totalLength = PathLength();
            facingOut = false;
            distance = Mathf.Max(0f, totalLength - fromMetres);
            speed = cruiseSpeed * 0.8f;
            car.gameObject.SetActive(true);
            SetDriverVisible(true);
            PlaceCar(distance);
            if (engine != null)
            {
                engine.SetOutside(true);
                engine.SetRunning(true);
            }
            while (true)
            {
                float remaining = totalLength - distance;
                float target = Mathf.Min(cruiseSpeed * 0.8f, Mathf.Sqrt(Mathf.Max(0f, remaining) * 2f * 1.4f) + 0.15f);
                speed = Mathf.MoveTowards(speed, target, acceleration * Time.deltaTime);
                float step = speed * Time.deltaTime;
                distance = Mathf.Min(totalLength, distance + step);
                PlaceCar(distance);
                SpinWheels(step);
                if (engine != null) engine.SetDrive(speed, 0.35f);
                if (remaining <= 0.05f) break;
                yield return null;
            }
            speed = 0f;
            if (engine != null) engine.SetDrive(0f, 0f);
            yield return new WaitForSeconds(1.2f);
            if (engine != null) engine.SetRunning(false);
            yield return new WaitForSeconds(1.4f);
            SetDriverVisible(false);
        }

        /// <summary>
        /// The sheriff gets in: the engine catches, the truck backs out in an arc, pulls forward
        /// round onto the road and drives off down the mountain until it is gone in the snow.
        /// </summary>
        public IEnumerator DriveAway(System.Func<Vector3, bool> seen)
        {
            if (car == null || path == null || path.Length < 2) yield break;
            if (totalLength <= 0f) totalLength = PathLength();
            SetDriverVisible(true);
            if (engine != null)
            {
                engine.SetOutside(true);
                engine.Crank(1.1f);
            }
            yield return new WaitForSeconds(1.1f);
            if (engine != null)
            {
                engine.SetRunning(true);
                engine.SetDrive(0f, 0.6f);
            }
            yield return new WaitForSeconds(1.6f);

            // Back down the way it came for a few metres (the road is known to be clear)...
            facingOut = false;
            distance = totalLength;
            for (float backed = 0f; backed < 9f;)
            {
                float remaining = 9f - backed;
                speed = Mathf.MoveTowards(speed, Mathf.Min(2.2f, Mathf.Sqrt(remaining * 3f) + 0.1f), 1.6f * Time.deltaTime);
                float step = speed * Time.deltaTime;
                backed += step;
                distance -= step;
                PlaceCar(distance);
                SpinWheels(-step);
                if (engine != null) engine.SetDrive(speed, 0.35f);
                yield return null;
            }
            yield return new WaitForSeconds(0.4f);

            // ...then a K-turn on the road: reverse with the wheel hard over, forward the other way.
            Vector3 pos = car.position;
            float yaw = car.eulerAngles.y;
            const float turnRadius = 5.2f;
            float side = ClearerSide(pos, yaw, turnRadius);
            float arc = turnRadius * Mathf.PI * 0.5f;
            yield return FreeDrive(pos, yaw, -1f, side, arc, turnRadius, r => { pos = r.Item1; yaw = r.Item2; });
            yield return new WaitForSeconds(0.5f);
            yield return FreeDrive(pos, yaw, 1f, -side, arc * 0.8f, turnRadius, r => { pos = r.Item1; yaw = r.Item2; });
            float join = Mathf.Max(0f, totalLength - 30f);
            Vector3 joinPoint = Sample(join);
            float joinYaw = Quaternion.LookRotation(Sample(join - 2f) - Sample(join + 2f)).eulerAngles.y;
            yield return SteerTo(pos, yaw, joinPoint, joinYaw, r => { pos = r.Item1; yaw = r.Item2; });

            // Down the road, facing out, until it is lost in the snow.
            facingOut = true;
            distance = join;
            float unseenFor = 0f;
            while (distance > 2f)
            {
                speed = Mathf.MoveTowards(speed, cruiseSpeed * 0.85f, acceleration * Time.deltaTime);
                float step = speed * Time.deltaTime;
                distance -= step;
                PlaceCar(distance);
                SpinWheels(step);
                if (engine != null) engine.SetDrive(speed, 0.45f);
                bool visible = seen != null && seen(car.position + Vector3.up);
                unseenFor = visible ? 0f : unseenFor + Time.deltaTime;
                // A good way further than the eye follows it: well round the bends, out of sight.
                if (totalLength - distance > 210f && unseenFor > 2f) break;
                yield return null;
            }
            // Past the end of the road it knows: straight on the same way until nobody can see it.
            Vector3 heading = car.forward;
            heading.y = 0f;
            heading = heading.sqrMagnitude > 0.01f ? heading.normalized : Vector3.back;
            for (float t = 0f; t < 30f && unseenFor < 2f; t += Time.deltaTime)
            {
                float step = speed * Time.deltaTime;
                car.position += heading * step;
                SpinWheels(step);
                bool visible = seen != null && seen(car.position + Vector3.up);
                unseenFor = visible ? 0f : unseenFor + Time.deltaTime;
                yield return null;
            }
            if (engine != null) engine.SetRunning(false);
            yield return new WaitForSeconds(1.5f);
            facingOut = false;
            car.gameObject.SetActive(false);
        }

        private IEnumerator FreeDrive(Vector3 pos, float yaw, float direction, float steer, float metres, float radius,
                                      System.Action<System.Tuple<Vector3, float>> done)
        {
            float travelled = 0f;
            speed = 0f;
            while (travelled < metres)
            {
                float remaining = metres - travelled;
                float target = Mathf.Min(2.4f, Mathf.Sqrt(remaining * 2f * 1.5f) + 0.1f);
                speed = Mathf.MoveTowards(speed, target, 1.8f * Time.deltaTime);
                float step = speed * Time.deltaTime;
                travelled += step;
                yaw += direction * steer * step / radius * Mathf.Rad2Deg;
                Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                pos += rot * Vector3.forward * step * direction;
                PlaceFree(pos, rot);
                SpinWheels(step * direction);
                if (engine != null) engine.SetDrive(speed, 0.4f);
                yield return null;
            }
            done(System.Tuple.Create(pos, yaw));
        }

        private IEnumerator SteerTo(Vector3 pos, float yaw, Vector3 goal, float goalYaw, System.Action<System.Tuple<Vector3, float>> done)
        {
            speed = 0f;
            for (float t = 0f; t < 25f; t += Time.deltaTime)
            {
                Vector3 to = goal - pos;
                to.y = 0f;
                if (to.magnitude < 1.2f) break;
                // Aim a little past the join point along the road so the truck lines up with it.
                Vector3 aim = goal + Quaternion.Euler(0f, goalYaw, 0f) * Vector3.forward * Mathf.Min(6f, to.magnitude * 0.5f);
                Vector3 toAim = aim - pos;
                toAim.y = 0f;
                float wanted = Quaternion.LookRotation(toAim).eulerAngles.y;
                speed = Mathf.MoveTowards(speed, 3.2f, 1.8f * Time.deltaTime);
                float step = speed * Time.deltaTime;
                float maxTurn = step / 5.2f * Mathf.Rad2Deg;
                yaw = Mathf.MoveTowardsAngle(yaw, wanted, maxTurn);
                Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                pos += rot * Vector3.forward * step;
                PlaceFree(pos, rot);
                SpinWheels(step);
                if (engine != null) engine.SetDrive(speed, 0.5f);
                yield return null;
            }
            done(System.Tuple.Create(pos, yaw));
        }

        /// <summary>Which way to swing the K-turn: the side with fewer trunks and walls in the way.</summary>
        private float ClearerSide(Vector3 pos, float yaw, float radius)
        {
            float best = 1f;
            int bestHits = int.MaxValue;
            foreach (float side in new[] { 1f, -1f })
            {
                int hits = 0;
                float y = yaw;
                Vector3 p = pos;
                for (int i = 0; i < 12; i++)
                {
                    float step = radius * Mathf.PI * 0.5f / 12f;
                    y += -side * step / radius * Mathf.Rad2Deg;
                    Vector3 next = p - Quaternion.Euler(0f, y, 0f) * Vector3.forward * step;
                    // The back of the truck sweeps 2.5 m behind its centre.
                    Vector3 tail = next - Quaternion.Euler(0f, y, 0f) * Vector3.forward * 2.5f;
                    foreach (Collider c in Physics.OverlapSphere(tail + Vector3.up * 1.1f, 1.1f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        if (c.transform.IsChildOf(car) || c.GetComponentInParent<SnowSurface>() != null || c is TerrainCollider) continue;
                        hits++;
                    }
                    p = next;
                }
                if (hits < bestHits)
                {
                    bestHits = hits;
                    best = side;
                }
            }
            return best;
        }

        /// <summary>Places the truck at a free position and heading, wheels on the ground.</summary>
        private void PlaceFree(Vector3 pos, Quaternion rot)
        {
            Vector3 front = pos + rot * Vector3.forward * (wheelBase * 0.5f);
            Vector3 back = pos - rot * Vector3.forward * (wheelBase * 0.5f);
            front.y = GroundHeight(front);
            back.y = GroundHeight(back);
            Vector3 forward = front - back;
            car.SetPositionAndRotation((front + back) * 0.5f, Quaternion.LookRotation(forward.normalized, Vector3.up));
        }

        private bool facingOut;

        /// <summary>True once the truck has stopped at the end of the road in the yard.</summary>
        public bool IsParked => car != null && car.gameObject.activeSelf && !facingOut && totalLength > 0f && totalLength - distance < 0.1f && speed < 0.01f;

        /// <summary>Runs the ride. Yield on it from the day script. Holding Tab skips it.</summary>
        public IEnumerator Play()
        {
            if (!IsPrepared) Prepare();
            if (!IsPrepared) yield break;

            arrived = false;
            rideTalkDone = false;
            rideDone = false;
            skipHeld = 0f;
            HoldRideWeather();
            Coroutine drive = StartCoroutine(Drive());
            Coroutine ride = StartCoroutine(Ride());

            bool skipped = false;
            float shown = 0f;
            while (!rideDone)
            {
                shown += Time.unscaledDeltaTime;
                skipped = UpdateSkip(shown);
                if (skipped) break;
                yield return null;
            }
            SetSkipHint(0f, 0f);

            if (skipped)
            {
                StopCoroutine(ride);
                if (Game.Dialogue != null) Game.Dialogue.Interrupt();
                if (engine != null) engine.SetRunning(false);
                if (Game.Fader != null) yield return Game.Fader.FadeOut(0.8f);
                StopCoroutine(drive);
            }
            else
            {
                if (engine != null) engine.SetRunning(false);
                if (Game.Fader != null) yield return Game.Fader.FadeOut(2f);
            }

            Disembark();
            if (Game.Clock != null) Game.Clock.SetHour(wakeHour);
            car.gameObject.SetActive(false);
            // The storm that brought them up the mountain passes slowly once the player is inside.
            if (Game.Weather != null) Game.Weather.ReturnToDayWeather(stormPassSeconds, stormPassDelay);
            yield return Wait(1.5f);
            if (Game.Fader != null) yield return Game.Fader.FadeIn(2.5f);
            HasPlayed = true;
        }

        private IEnumerator Ride()
        {
            yield return Wait(1.5f);
            foreach (string key in RideKeys)
            {
                if (Game.Dialogue != null) yield return Game.Dialogue.Say(SheriffId, key);
                yield return Wait(0.8f);
            }
            rideTalkDone = true;

            while (totalLength - distance > arrivalTalkDistance) yield return null;
            if (Game.Dialogue != null) yield return Game.Dialogue.Say(SheriffId, ArrivalKey);
            while (!arrived) yield return null;
            yield return Wait(1f);
            rideDone = true;
        }

        /// <summary>Test hook (automated play-throughs): skip the ride as if Tab were held.</summary>
        public static bool AutoSkip { get; set; }

        // Domain reload is off: reset the hook so it never carries into a real play session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetTestHooks() => AutoSkip = false;

        /// <summary>Tab held for skipHoldSeconds skips the ride. The hint is faint and brightens while held.</summary>

        private bool UpdateSkip(float shownSeconds)
        {
            if (AutoSkip) return true;
            Keyboard keyboard = Keyboard.current;
            bool holding = keyboard != null && keyboard.tabKey.isPressed;
            skipHeld = holding ? skipHeld + Time.unscaledDeltaTime : Mathf.MoveTowards(skipHeld, 0f, Time.unscaledDeltaTime * 3f);
            float progress = Mathf.Clamp01(skipHeld / Mathf.Max(0.1f, skipHoldSeconds));
            // Readable for the first seconds, then it stays out of the way until Tab is touched.
            float idle = Mathf.Lerp(0.7f, 0.28f, Mathf.InverseLerp(6f, 9f, shownSeconds));
            SetSkipHint(Mathf.Min(1f, shownSeconds * 1.5f) * (skipHeld > 0f ? 1f : idle), progress);
            return progress >= 1f;
        }

        private void SetSkipHint(float alpha, float progress)
        {
            if (skipHint != null) skipHint.alpha = alpha;
            if (skipFill != null) skipFill.fillAmount = progress;
        }

        private void HoldRideWeather()
        {
            if (Game.Clock != null && !HasPlayed) Game.Clock.SetHour(rideHour);
            if (Game.Weather == null || Game.Weather.ScriptedHold) return;
            Game.Weather.ScriptedHold = true;
            Game.Weather.Snap(rideWeather);
        }

        private IEnumerator Wait(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        private void Disembark()
        {
            if (rider == null) return;
            rider.transform.SetParent(riderOriginalParent, true);
            rider.transform.localScale = Vector3.one;
            if (riderController != null) riderController.enabled = true;
            if (wakeSpot != null) rider.Teleport(wakeSpot.position, wakeSpot.rotation);
            rider.ClearLookLimit();
            rider.SetPitch(10f);
            rider.RemoveLock(this);
        }

        private IEnumerator Drive()
        {
            while (!arrived)
            {
                float remaining = totalLength - distance;
                float target = cruiseSpeed;
                if (!rideTalkDone && remaining < slowDownDistance) target = waitingSpeed;
                // Brake smoothly into the yard.
                target = Mathf.Min(target, Mathf.Sqrt(Mathf.Max(0f, remaining) * 2f * 1.6f) + 0.2f);
                speed = Mathf.MoveTowards(speed, target, acceleration * Time.deltaTime);

                float step = speed * Time.deltaTime;
                distance = Mathf.Min(totalLength, distance + step);
                PlaceCar(distance);
                SpinWheels(step);
                Steer(step);
                if (engine != null)
                {
                    float accel = (speed - lastSpeed) / Mathf.Max(1e-4f, Time.deltaTime);
                    engine.SetDrive(speed, Mathf.Clamp01(0.3f + accel * 0.4f));
                }
                lastSpeed = speed;

                if (remaining <= 0.05f)
                {
                    arrived = true;
                    speed = 0f;
                }
                yield return null;
            }
        }

        private void PlaceCar(float at)
        {
            // Facing out: driving back down the road, the nose points to the far end.
            Vector3 front = Sample(at + (facingOut ? -1f : 1f) * wheelBase * 0.5f);
            Vector3 back = Sample(at - (facingOut ? -1f : 1f) * wheelBase * 0.5f);
            front.y = GroundHeight(front);
            back.y = GroundHeight(back);
            Vector3 center = (front + back) * 0.5f;
            Vector3 forward = front - back;
            if (forward.sqrMagnitude < 1e-4f) forward = car.forward;
            car.SetPositionAndRotation(center, Quaternion.LookRotation(forward.normalized, Vector3.up));

            // Washboard snow road: a little body shake that grows with speed.
            if (body != null)
            {
                float t = Time.time;
                float amount = bumpiness * Mathf.Clamp01(speed / cruiseSpeed);
                body.localPosition = new Vector3(0f, (Mathf.PerlinNoise(t * 3.1f, 0.3f) - 0.5f) * amount * 2f, 0f);
                body.localRotation = Quaternion.Euler((Mathf.PerlinNoise(t * 2.3f, 5.1f) - 0.5f) * amount * 40f, 0f,
                                                      (Mathf.PerlinNoise(t * 1.7f, 9.7f) - 0.5f) * amount * 60f);
            }
        }

        /// <summary>Turns the steering wheel to match how the road bends (bicycle model).</summary>
        private void Steer(float step)
        {
            float yaw = car.eulerAngles.y;
            float yawDelta = Mathf.DeltaAngle(lastYaw, yaw) * Mathf.Deg2Rad;
            lastYaw = yaw;
            if (steeringWheel == null) return;

            float curvature = step > 1e-4f ? yawDelta / step : 0f;
            float roadWheel = Mathf.Atan(wheelBase * curvature) * Mathf.Rad2Deg;
            float target = Mathf.Clamp(roadWheel * steeringRatio, -maxSteeringAngle, maxSteeringAngle);
            steeringAngle = Mathf.Lerp(steeringAngle, target, 1f - Mathf.Exp(-Time.deltaTime * 2.5f));
            // Positive yaw (turning right) turns the rim clockwise as seen by the driver
            // (the rim's +Y faces the driver; a positive turn about it moves the top to the right).
            steeringWheel.localRotation = steeringRest * Quaternion.Euler(0f, steeringAngle, 0f);
        }

        private void SpinWheels(float step)
        {
            if (wheels == null) return;
            float degrees = step / (2f * Mathf.PI * wheelRadius) * 360f;
            foreach (Transform wheel in wheels)
            {
                if (wheel != null) wheel.Rotate(Vector3.right, degrees, Space.Self);
            }
        }

        private float GroundHeight(Vector3 point)
        {
            Vector3 origin = point + Vector3.up * 30f;
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 80f, groundMask, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.GetComponentInParent<SnowSurface>() == null) continue;
                best = Mathf.Max(best, hit.point.y);
            }
            return float.IsNegativeInfinity(best) ? point.y : best;
        }

        private float PathLength()
        {
            float length = 0f;
            for (int i = 1; i < path.Length; i++) length += Vector3.Distance(path[i - 1], path[i]);
            return length;
        }

        private Vector3 Sample(float at)
        {
            at = Mathf.Clamp(at, 0f, totalLength);
            for (int i = 1; i < path.Length; i++)
            {
                float segment = Vector3.Distance(path[i - 1], path[i]);
                if (at <= segment) return Vector3.Lerp(path[i - 1], path[i], segment > 0f ? at / segment : 0f);
                at -= segment;
            }
            return path[path.Length - 1];
        }

#if UNITY_EDITOR
        /// <summary>Editor builder hook.</summary>
        public void Configure(Transform carRoot, Transform carBody, Transform seat, Transform[] wheelTransforms,
                              Vector3[] worldPath, Transform wake)
        {
            car = carRoot;
            body = carBody;
            passengerSeat = seat;
            wheels = wheelTransforms;
            path = worldPath;
            wakeSpot = wake;
        }

        public void ConfigureCab(Transform wheel, CarEngineAudio engineAudio)
        {
            steeringWheel = wheel;
            engine = engineAudio;
        }

        public void ConfigureSkip(CanvasGroup hint, Image fill)
        {
            skipHint = hint;
            skipFill = fill;
            if (skipHint != null) skipHint.alpha = 0f;
        }
#endif
    }
}
