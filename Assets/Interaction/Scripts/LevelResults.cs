using Outlastaphobia.Acrophobia;
using Outlastaphobia.Megalophobia;
using UnityEngine;

namespace Outlastaphobia.Interaction
{
    public static class LevelResults
    {
        public enum Outcome { None, Won, Quit }

        public static Outcome Pending { get; private set; }
        public static string Level { get; private set; }

        [RuntimeInitializeOnLoadMethod]
        static void Listen()
        {
            Clear();
            AcrophobiaLevel.Finished -= OnAcrophobia;
            AcrophobiaLevel.Finished += OnAcrophobia;
            MegalophobiaLevel.Finished -= OnMegalophobia;
            MegalophobiaLevel.Finished += OnMegalophobia;
        }

        public static void Clear() => Pending = Outcome.None;

        static void OnAcrophobia(AcrophobiaLevel level, LevelResult result) =>
            Store("Acrophobia", result == LevelResult.ReachedGoal);

        static void OnMegalophobia(MegalophobiaLevel level, MegalophobiaResult result) =>
            Store("Megalophobia", result == MegalophobiaResult.Win);

        static void Store(string level, bool won)
        {
            Level = level;
            Pending = won ? Outcome.Won : Outcome.Quit;
        }
    }
}
