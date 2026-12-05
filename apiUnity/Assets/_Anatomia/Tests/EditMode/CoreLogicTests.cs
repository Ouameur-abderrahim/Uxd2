using System.Collections.Generic;
using System.IO;
using Anatomia.Anatomy;
using Anatomia.AR;
using Anatomia.Core;
using Anatomia.Education;
using Anatomia.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace Anatomia.Tests
{
    public class BreathingCycleTests
    {
        [Test]
        public void Amount_IsZeroAtStart_PeaksAtEndOfInspiration_ReturnsToZero()
        {
            Assert.AreEqual(0f, BreathingCycle.Amount(0f, 0.4f), 1e-4f);
            Assert.AreEqual(1f, BreathingCycle.Amount(0.4f, 0.4f), 1e-4f);
            Assert.AreEqual(0f, BreathingCycle.Amount(0.9999f, 0.4f), 1e-3f);
        }

        [Test]
        public void Amount_IsMonotonic_DuringEachPhase()
        {
            float prev = -1f;
            for (float t = 0f; t <= 0.4f; t += 0.01f) { float a = BreathingCycle.Amount(t); Assert.GreaterOrEqual(a, prev - 1e-5f); prev = a; }
            prev = 2f;
            for (float t = 0.4f; t < 1f; t += 0.01f) { float a = BreathingCycle.Amount(t); Assert.LessOrEqual(a, prev + 1e-5f); prev = a; }
        }

        [Test]
        public void Phase_ReportsInspirationThenExpiration()
        {
            Assert.AreEqual(BreathingPhase.Inspiration, BreathingCycle.Phase(0.1f));
            Assert.AreEqual(BreathingPhase.Expiration, BreathingCycle.Phase(0.7f));
        }

        [Test]
        public void CycleSeconds_MatchesBreathsPerMinuteAndSpeed()
        {
            Assert.AreEqual(60f / 14f, BreathingCycle.CycleSeconds(14f, 1f), 1e-4f);
            Assert.AreEqual(60f / 14f / 2f, BreathingCycle.CycleSeconds(14f, 2f), 1e-4f);
        }

        [Test]
        public void ThoraxFrame_AnteriorPointsFromSpineToSternum()
        {
            var f = ThoraxFrame.Compute(new Vector3(0, 1, -0.1f), new Vector3(0, 1.05f, 0.1f));
            Assert.That(Vector3.Dot(f.Anterior, Vector3.forward), Is.GreaterThan(0.99f));
            Assert.That(Mathf.Abs(Vector3.Dot(f.Lateral, Vector3.right)), Is.GreaterThan(0.99f));
        }
    }

    public class QuizSessionTests
    {
        static OrganData Organ(string id) { var o = ScriptableObject.CreateInstance<OrganData>(); o.id = id; return o; }

        static QuizQuestion Mcq(int correct) => new QuizQuestion
        {
            type = QuestionType.MultipleChoice,
            prompt = new LocalizedText("Q", "Q"),
            options = new List<LocalizedText> { new LocalizedText("a", "a"), new LocalizedText("b", "b"), new LocalizedText("c", "c") },
            correctIndex = correct
        };

        [Test]
        public void Scoring_CountsCorrectAnswers_AndCompletes()
        {
            var target = Organ("diaphragm");
            var s = new QuizSession(new List<QuizQuestion>
            {
                Mcq(1), Mcq(0),
                new QuizQuestion { type = QuestionType.Identify, prompt = new LocalizedText("Q", "Q"), targetOrgan = target }
            });
            Assert.AreEqual(3, s.Count);
            Assert.IsTrue(s.AnswerChoice(1).Correct);
            Assert.IsTrue(s.Next());
            var r = s.AnswerChoice(2);
            Assert.IsTrue(r.Accepted);
            Assert.IsFalse(r.Correct);
            Assert.AreEqual(0, r.CorrectIndex);
            Assert.IsTrue(s.Next());
            Assert.IsTrue(s.AnswerIdentify(target).Correct);
            Assert.IsFalse(s.Next());
            Assert.IsTrue(s.IsComplete);
            Assert.AreEqual(2, s.Score);
            Assert.AreEqual(67, s.Percent);
            Assert.AreEqual(2, s.Stars);
        }

        [Test]
        public void AnsweringTwice_IsRejected()
        {
            var s = new QuizSession(new List<QuizQuestion> { Mcq(0) });
            Assert.IsTrue(s.AnswerChoice(0).Accepted);
            Assert.IsFalse(s.AnswerChoice(0).Accepted);
            Assert.AreEqual(1, s.Score);
        }

        [Test]
        public void WrongQuestionType_AndInvalidOption_AreRejected()
        {
            var s = new QuizSession(new List<QuizQuestion> { Mcq(0) });
            Assert.IsFalse(s.AnswerIdentify(Organ("x")).Accepted);
            Assert.IsFalse(s.AnswerChoice(7).Accepted);
            Assert.IsFalse(s.CurrentAnswered);
        }

        [Test]
        public void InvalidQuestions_AreFilteredOut()
        {
            var bad = Mcq(5);
            var s = new QuizSession(new List<QuizQuestion> { bad, Mcq(0), null });
            Assert.AreEqual(1, s.Count);
        }

        [Test]
        public void Shuffle_IsDeterministicForSeed_AndKeepsAllQuestions()
        {
            var qs = new List<QuizQuestion>();
            for (int i = 0; i < 10; i++) qs.Add(Mcq(i % 3));
            var a = new QuizSession(qs, true, 42);
            var b = new QuizSession(qs, true, 42);
            Assert.AreEqual(10, a.Count);
            for (int i = 0; i < 10; i++) { Assert.AreSame(a.Current, b.Current); a.AnswerChoice(0); b.AnswerChoice(0); a.Next(); b.Next(); }
        }

        [TestCase(1f, 3)] [TestCase(0.9f, 3)] [TestCase(0.6f, 2)] [TestCase(0.3f, 1)] [TestCase(0.1f, 0)]
        public void Stars_Thresholds(float ratio, int stars) => Assert.AreEqual(stars, QuizSession.StarsFor(ratio));
    }

    public class GuidedTourTests
    {
        [Test]
        public void NavigatesForwardAndBack_AndFinishes()
        {
            var tour = new GuidedTour(new[] { new LearningCard(), new LearningCard(), new LearningCard() });
            Assert.IsTrue(tour.IsFirst);
            Assert.IsFalse(tour.Previous());
            Assert.IsTrue(tour.Next());
            Assert.IsTrue(tour.Next());
            Assert.IsTrue(tour.IsLast);
            Assert.IsFalse(tour.Next());
            Assert.IsTrue(tour.Finished);
            Assert.IsTrue(tour.Previous());
            Assert.AreEqual(1, tour.Index);
        }
    }

    public class ProgressStoreTests
    {
        string m_Path;

        [SetUp] public void SetUp() => m_Path = Path.Combine(Path.GetTempPath(), "anatomia_test_" + System.Guid.NewGuid() + ".json");
        [TearDown] public void TearDown() { foreach (var p in new[] { m_Path, m_Path + ".corrupt", m_Path + ".tmp" }) if (File.Exists(p)) File.Delete(p); }

        [Test]
        public void SaveAndLoad_RoundTrips()
        {
            var a = new ProgressStore(m_Path);
            a.RecordQuiz("respiratory", 7, 10);
            Assert.IsTrue(a.MarkOrganViewed("respiratory", "trachea"));
            Assert.IsFalse(a.MarkOrganViewed("respiratory", "trachea"));
            a.MarkTourCompleted("respiratory");
            a.Data.language = "en";
            Assert.IsTrue(a.Save());

            var b = new ProgressStore(m_Path);
            b.Load();
            var s = b.GetSystem("respiratory");
            Assert.AreEqual(7, s.bestScore);
            Assert.AreEqual(1, s.attempts);
            Assert.IsTrue(s.tourCompleted);
            CollectionAssert.Contains(s.organsViewed, "trachea");
            Assert.AreEqual("en", b.Data.language);
        }

        [Test]
        public void BestScore_KeepsHighestRatio()
        {
            var store = new ProgressStore(m_Path);
            store.RecordQuiz("r", 8, 10);
            store.RecordQuiz("r", 5, 10);
            var s = store.GetSystem("r");
            Assert.AreEqual(8, s.bestScore);
            Assert.AreEqual(5, s.lastScore);
            Assert.AreEqual(2, s.attempts);
        }

        [Test]
        public void CorruptFile_IsBackedUpAndReset()
        {
            File.WriteAllText(m_Path, "{ not json");
            var store = new ProgressStore(m_Path);
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Progress file unreadable"));
            store.Load();
            Assert.IsNotNull(store.Data);
            Assert.AreEqual(0, store.Data.systems.Count);
            Assert.IsTrue(File.Exists(m_Path + ".corrupt"));
        }

        [Test]
        public void Completion_CombinesActivities()
        {
            var store = new ProgressStore(m_Path);
            Assert.AreEqual(0f, store.Completion("r", 9), 1e-4f);
            for (int i = 0; i < 9; i++) store.MarkOrganViewed("r", "o" + i);
            store.MarkTourCompleted("r");
            store.MarkBreathingViewed("r");
            store.RecordQuiz("r", 10, 10);
            Assert.AreEqual(1f, store.Completion("r", 9), 1e-4f);
        }
    }

    public class EventBusTests
    {
        struct TestEvent { public int Value; }

        [TearDown] public void TearDown() => EventBus<TestEvent>.Clear();

        [Test]
        public void Publish_ReachesSubscribers_AndUnsubscribeStops()
        {
            int sum = 0;
            void Handler(TestEvent e) => sum += e.Value;
            EventBus<TestEvent>.Subscribe(Handler);
            EventBus<TestEvent>.Subscribe(Handler); // duplicate subscriptions are ignored
            EventBus<TestEvent>.Publish(new TestEvent { Value = 2 });
            Assert.AreEqual(2, sum);
            EventBus<TestEvent>.Unsubscribe(Handler);
            EventBus<TestEvent>.Publish(new TestEvent { Value = 5 });
            Assert.AreEqual(2, sum);
        }

        [Test]
        public void ThrowingHandler_DoesNotBlockOthers()
        {
            bool reached = false;
            EventBus<TestEvent>.Subscribe(_ => throw new System.InvalidOperationException("boom"));
            EventBus<TestEvent>.Subscribe(_ => reached = true);
            UnityEngine.TestTools.LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("boom"));
            EventBus<TestEvent>.Publish(default);
            Assert.IsTrue(reached);
        }
    }

    public class LocalizationTests
    {
        [TearDown] public void TearDown() { Loc.SetLanguage(Language.French); Loc.LoadFromText(Resources.Load<TextAsset>(Loc.ResourcePath)?.text ?? ""); }

        [Test]
        public void Parse_HandlesCommentsEscapesAndFallback()
        {
            Loc.LoadFromText("# comment\nhello | Bonjour\\nami | Hello\\nfriend\nonlyfr | Seulement |\n");
            Loc.SetLanguage(Language.French);
            Assert.AreEqual("Bonjour\nami", Loc.Get("hello"));
            Loc.SetLanguage(Language.English);
            Assert.AreEqual("Hello\nfriend", Loc.Get("hello"));
            Assert.AreEqual("Seulement", Loc.Get("onlyfr"));
            Assert.AreEqual("missing.key", Loc.Get("missing.key"));
        }

        [Test]
        public void LocalizedText_FallsBackToFrench()
        {
            var t = new LocalizedText("Poumon", "");
            Assert.AreEqual("Poumon", t.Get(Language.English));
            Assert.IsFalse(t.IsComplete);
        }

        [Test]
        public void Format_InsertsArguments()
        {
            Loc.LoadFromText("score | Score : {0} | Score: {0}");
            Loc.SetLanguage(Language.English);
            Assert.AreEqual("Score: 7", Loc.Format("score", 7));
        }
    }

    public class GestureMathTests
    {
        [Test]
        public void Pinch_IsDistanceRatio()
        {
            Assert.AreEqual(2f, GestureMath.PinchFactor(new Vector2(0, 0), new Vector2(10, 0), new Vector2(0, 0), new Vector2(20, 0)), 1e-4f);
            Assert.AreEqual(1f, GestureMath.PinchFactor(Vector2.zero, Vector2.zero, Vector2.one, Vector2.one), 1e-4f);
        }

        [Test]
        public void Twist_IsSignedAngle()
        {
            Assert.AreEqual(90f, GestureMath.TwistDegrees(Vector2.zero, Vector2.right, Vector2.zero, Vector2.up), 1e-3f);
            Assert.AreEqual(-90f, GestureMath.TwistDegrees(Vector2.zero, Vector2.up, Vector2.zero, Vector2.right), 1e-3f);
        }

        [Test]
        public void ReticleMesh_IsValid()
        {
            var m = PlacementReticle.BuildRing(0.1f, 0.01f, 32);
            Assert.Greater(m.vertexCount, 60);
            Assert.AreEqual(0, m.triangles.Length % 3);
            Object.DestroyImmediate(m);
        }
    }
}
