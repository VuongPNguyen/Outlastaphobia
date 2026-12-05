// Outlastaphobia - Level 2: Megalophobia. Builder, part 2: sound, the startle bird, the ambient flock,
// dust, rocking props, the edge vignette and the step feedback.

using System.Collections.Generic;
using Outlastaphobia.Acrophobia;
using UnityEngine;
using UnityEngine.Rendering;

namespace Outlastaphobia.Megalophobia.EditorTools
{
    public static partial class MegalophobiaLevelBuilder
    {
        static Material mVignette, mDust, mBird, mBeak;

        /// <summary>How many pigeons peck round the player's feet at the start.</summary>
        const int PigeonCount = 3;

        static void CreateAtmosphereMaterials()
        {
            // Drawn after the world but before the screen fade (4000) and the text (4003/4004).
            mVignette = Custom("Overlay_Vignette", "Outlastaphobia/Overlay Vignette");
            mVignette.SetColor("_Color", new Color(0f, 0f, 0f, 1f));
            mVignette.SetFloat("_Intensity", 0f);
            mVignette.renderQueue = 3990;

            mDust = Sprite("Sprite_Dust", tSoft, new Color(0.62f, 0.58f, 0.52f, 0.55f), false, false);
            mBird = Lit("Bird_Feathers", new Color(0.24f, 0.25f, 0.28f), 0.15f);
            mBeak = Lit("Bird_Beak", new Color(0.55f, 0.42f, 0.25f), 0.3f);
        }

        static void BuildAtmosphere(Transform root, MegalophobiaLevel level, Sentinel sentinel, StreetProps props,
                                    Dictionary<string, AudioClip> clips)
        {
            Transform atmosphere = Group("Atmosphere", root);
            Transform logic = level.transform;

            // ---- Sound.
            Transform audio = Group("Audio", atmosphere);
            var ambience = audio.gameObject.AddComponent<MegalophobiaAmbience>();
            ambience.drone = Source("Drone", audio, Vector3.zero, clips["drone_low_loop"], true, 0f, 1f, 1f);
            ambience.air = Source("Empty Streets Wind", audio, Vector3.zero, clips["wind_low_loop"], true, 0f, 1f, 1f);
            ambience.heartbeat = Source("Heartbeat", audio, Vector3.zero, clips["heartbeat_loop"], true, 0f, 1f, 1f);
            // The hunt's heartbeat: one beat at a time, slow and faint at first, racing at the end.
            ambience.heartSource = Source("Heart Beats", audio, Vector3.zero, null, false, 0f, 1f, 1f);
            ambience.heartBeatClip = clips["heart_beat"];
            ambience.oneShots = Source("One Shots", audio, Vector3.zero, null, false, 0f, 1f, 1f);
            // The hum and the steps come from the giant itself (distances are in world metres, so they do
            // not change when it grows).
            ambience.hum = Source("Hum", sentinel.head, sentinel.head.position, clips["sentinel_hum_loop"], true, 1f, 90f, 1200f);
            // Moved to wherever a hand comes down.
            ambience.stepSource = Source("Hand Impacts", audio, sentinel.transform.position, null, false, 0.85f, 120f, 1500f);
            ambience.footstep = clips["giant_step"];
            ambience.alertSting = clips["alert_sting"];
            ambience.grab = clips["grab_crush"];
            ambience.successChime = clips["success_chime"];

            // ---- The giant's own voice: groans, a slow heavy breath, teeth clicking, fingertips scraping roofs.
            sentinel.voice = Source("Voice", sentinel.head, sentinel.head.position, null, false, 1f, 140f, 2200f);
            sentinel.breath = Source("Breath", sentinel.head, sentinel.head.position, clips["giant_breath_loop"], true, 1f, 100f, 1200f);
            sentinel.breath.volume = 0.8f;
            sentinel.handAudio = Source("Roof Scrape", audio, sentinel.transform.position, clips["roof_scrape"], true, 1f, 100f, 1500f);
            sentinel.groans = new[] { clips["giant_groan_a"], clips["giant_groan_b"] };
            sentinel.inhale = clips["giant_inhale"];
            sentinel.teethClick = clips["teeth_click"];
            sentinel.roofScrape = clips["roof_scrape"];

            // ---- The pigeons, pecking right next to the start (a random spot each time).
            var birds = new List<StartleBird>();
            for (int i = 0; i < PigeonCount; i++)
                birds.Add(BuildStartleBird(atmosphere, "Startle Bird " + (i + 1), clips, props.nearPerches, level.startPoint, i));

            // ---- Ambient flock circling high over the plaza (BirdFlock, reused from the Acrophobia level).
            Transform flock = Group("Ambient Birds", atmosphere);
            var flockBirds = new List<Transform>();
            for (int i = 0; i < 6; i++)
            {
                Transform b = Group("Bird " + (i + 1), flock);
                LocalBox("Body", b, Vector3.zero, new Vector3(0.1f, 0.08f, 0.42f), mBird);
                foreach (float sx in new[] { -1f, 1f })
                {
                    Transform wing = Group(sx < 0 ? "WingL" : "WingR", b);
                    wing.localPosition = new Vector3(sx * 0.05f, 0.02f, 0.03f);
                    LocalBox("Wing", wing, new Vector3(sx * 0.25f, 0f, 0f), new Vector3(0.5f, 0.012f, 0.2f), mBird);
                }
                b.localPosition = new Vector3(10f + i * 2f, 48f, 70f);
                flockBirds.Add(b);
            }
            var flockLogic = flock.gameObject.AddComponent<BirdFlock>();
            flockLogic.birds = flockBirds.ToArray();
            flockLogic.orbitCentre = new Vector3(8f, 48f, 75f);
            flockLogic.orbitRadius = 38f;
            flockLogic.orbitSpeed = 6f;
            flockLogic.spread = 6f;

            // ---- Things that react to the giant's steps.
            var shaking = new List<ShakeProp>();
            foreach (Transform t in props.shakeable)
            {
                var shake = t.gameObject.AddComponent<ShakeProp>();
                bool sign = t.name.Contains("Sign");
                shake.maxAngle = sign ? 14f : 1.6f;
                shake.frequency = sign ? 1.1f : 2.2f;
                shake.damping = sign ? 0.9f : 1.8f;
                shaking.Add(shake);
            }
            var dust = new List<ParticleSystem>();
            Transform dustGroup = Group("Falling Dust", atmosphere);
            foreach (Vector3 p in props.dustPoints) dust.Add(BuildDust(dustGroup, p));

            var vignette = logic.gameObject.AddComponent<EdgeVignette>();
            vignette.vignetteMaterial = mVignette;

            var quake = logic.gameObject.AddComponent<QuakeFeedback>();
            quake.sentinel = sentinel;
            quake.ambience = ambience;
            quake.vignette = vignette;
            quake.props = shaking.ToArray();
            quake.dust = dust.ToArray();

            level.ambience = ambience;
            level.vignette = vignette;
            level.birds = birds.ToArray();
        }

        /// <summary>A pigeon that lands on one of 'perches' (picked at random each attempt, away from the start).</summary>
        static StartleBird BuildStartleBird(Transform parent, string name, Dictionary<string, AudioClip> clips, List<Transform> perches, Transform start, int index)
        {
            Transform birdRoot = Group(name, parent);
            birdRoot.position = perches.Count > 0 ? perches[(index * 4) % perches.Count].position : new Vector3(index * 1.5f - 1.5f, 0f, 2f);
            birdRoot.rotation = Quaternion.Euler(0f, -110f, 0f);

            Transform visual = Group("Visual", birdRoot);
            visual.localPosition = new Vector3(0f, 0.075f, 0f);
            Sphere("Body", visual, Vector3.zero, new Vector3(0.13f, 0.12f, 0.24f), mBird);
            LocalBox("Tail", visual, new Vector3(0f, 0.01f, -0.15f), new Vector3(0.08f, 0.015f, 0.1f), mBird);
            foreach (float sx in new[] { -1f, 1f })
                LocalBox(sx < 0 ? "Leg_L" : "Leg_R", visual, new Vector3(sx * 0.025f, -0.065f, 0f), new Vector3(0.012f, 0.03f, 0.012f), mBeak);

            Transform head = Group("Head", visual);
            head.localPosition = new Vector3(0f, 0.08f, 0.1f);
            Sphere("Skull", head, Vector3.zero, new Vector3(0.075f, 0.075f, 0.08f), mBird);
            LocalBox("Beak", head, new Vector3(0f, -0.005f, 0.05f), new Vector3(0.018f, 0.015f, 0.035f), mBeak);
            foreach (float sx in new[] { -1f, 1f })
                Sphere(sx < 0 ? "Eye_L" : "Eye_R", head, new Vector3(sx * 0.03f, 0.012f, 0.02f), new Vector3(0.012f, 0.012f, 0.012f), mPupil);

            var wings = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float sx = i == 0 ? -1f : 1f;
                Transform wing = Group(sx < 0 ? "WingL" : "WingR", visual);
                wing.localPosition = new Vector3(sx * 0.05f, 0.03f, 0f);
                LocalBox("Feathers", wing, new Vector3(sx * 0.08f, 0f, -0.02f), new Vector3(0.16f, 0.01f, 0.13f), mBird);
                wings[i] = wing;
            }

            AudioSource voice = Source("Voice", birdRoot, birdRoot.position, null, false, 1f, 2f, 45f);
            voice.transform.localPosition = new Vector3(0f, 0.1f, 0f);

            var bird = birdRoot.gameObject.AddComponent<StartleBird>();
            bird.visual = visual;
            bird.head = head;
            bird.wingLeft = wings[0];
            bird.wingRight = wings[1];
            bird.voice = voice;
            bird.screech = clips["bird_screech"];
            bird.chirp = clips["bird_chirp"];
            bird.flutter = clips["wing_flutter"];
            bird.flyDirection = new Vector3(0.6f, 0f, 1f); // only used if it is startled without a reason
            bird.perches = perches.ToArray();
            bird.avoid = start;
            bird.minDistance = 1.2f; // close, but not under the player's feet
            bird.spacing = 1.5f;
            return bird;
        }

        /// <summary>An idle particle system that QuakeFeedback makes shed a puff of dust and grit.</summary>
        static ParticleSystem BuildDust(Transform parent, Vector3 position)
        {
            var go = new GameObject("Dust");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // emit downwards
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.duration = 5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.09f);
            main.startColor = new Color(0.62f, 0.58f, 0.52f, 0.7f);
            main.gravityModifier = 0.12f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f; // only bursts from QuakeFeedback

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(1.6f, 1.2f, 0.05f);

            ParticleSystem.NoiseModule noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.15f;
            noise.frequency = 0.6f;

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.7f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = gradient;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = mDust;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }
    }
}
