#if UNITY_EDITOR

using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace JUTPSEditor
{
    public enum JUNameAxle { Unknown, Front, Rear }

    public enum JUNameSide { Unknown, Left, Right }

    // Compared with the words of the object name, in lower case and without accents.
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static partial class JUVehiclePartNames
    {
        public static readonly HashSet<string> WheelNames = new HashSet<string>
        {
            "wheel", "wheels", "whl", "tire", "tires", "tyre", "tyres", "rim", "rims",
            "roda", "rodas", "pneu", "pneus", "aro",
            "rueda", "ruedas", "llanta", "llantas", "neumatico", "neumaticos",
            "reifen", "rad", "roue", "roues", "ruota", "ruote", "wiel", "hjul", "koleso"
        };

        public static readonly HashSet<string> NotWheelNames = new HashSet<string>
        {
            "steering", "steer", "volante", "spare", "estepe", "repuesto",
            "collider", "colliders", "arch", "arches", "well", "house", "housing", "cover", "fender", "guard", "mudguard", "paralama", "guardabarros",
            "brake", "brakes", "caliper", "freio", "freno", "suspension", "suspensao", "axle", "eixo", "eje", "fork", "garfo", "swingarm",
            "skid", "skidmark", "smoke", "trail", "pedal", "chain", "gear", "wheelie"
        };

        public static readonly HashSet<string> FrontNames = new HashSet<string>
        {
            "front", "forward", "fwd", "frontal", "f",
            "dianteira", "dianteiro", "dianteiras", "frente",
            "delantera", "delantero", "vorne", "avant"
        };

        public static readonly HashSet<string> RearNames = new HashSet<string>
        {
            "rear", "back", "backward", "behind", "b",
            "traseira", "traseiro", "traseiras", "tras",
            "trasera", "trasero", "hinten", "arriere"
        };

        public static readonly HashSet<string> LeftNames = new HashSet<string>
        {
            "left", "lft", "l", "esquerda", "esquerdo", "esq", "izquierda", "izquierdo", "izq", "links", "gauche"
        };

        public static readonly HashSet<string> RightNames = new HashSet<string>
        {
            "right", "rgt", "rt", "direita", "direito", "dir", "derecha", "derecho", "der", "rechts", "droite"
        };

        // Axle and side in one word, like Wheel_FL or Rad_HR.
        public static readonly Dictionary<string, string> PositionCodes = new Dictionary<string, string>
        {
            { "fl", "front left" }, { "fr", "front right" },
            { "rl", "rear left" }, { "rr", "rear right" },
            { "bl", "rear left" }, { "br", "rear right" },
            { "lf", "front left" }, { "rf", "front right" },
            { "lr", "rear left" }, { "lb", "rear left" }, { "rb", "rear right" },
            { "vl", "front left" }, { "vr", "front right" },
            { "hl", "rear left" }, { "hr", "rear right" }
        };

        public static readonly HashSet<string> SteeringWheelNames = new HashSet<string>
        {
            "steering", "steeringwheel", "volante", "handlebar", "handlebars", "guidao", "guidon", "manubrio", "manillar", "lenker"
        };

        public static readonly HashSet<string> PedalBarNames = new HashSet<string>
        {
            "pedalbar", "crank", "crankset", "pedivela", "biela", "bielas", "pedalier"
        };

        public static readonly HashSet<string> PedalNames = new HashSet<string>
        {
            "pedal", "pedals", "pedais", "pedales"
        };

        public static readonly HashSet<string> TailNames = new HashSet<string>
        {
            "tail", "tailstrike", "tailguard", "rabeta"
        };

        public static readonly HashSet<string> NotTailNames = new HashSet<string>
        {
            "light", "lights", "lamp", "pipe", "exhaust", "luz", "lanterna", "escape", "escapamento"
        };

        public static readonly HashSet<string> ForkNames = new HashSet<string>
        {
            "fork", "forks", "garfo", "garfos", "bengala", "bengalas", "horquilla", "gabel", "fourche", "forcella"
        };

        public static readonly HashSet<string> SwingarmNames = new HashSet<string>
        {
            "swingarm", "swingarms", "balanca", "basculante", "basculantes", "schwinge", "forcellone"
        };

        public static readonly HashSet<string> SuspensionNames = new HashSet<string>
        {
            "suspension", "suspensions", "suspensao", "federung", "sospensione"
        };

        private const int MinPartialNameLength = 5;

        private static readonly Regex WordSplitter = new Regex(@"[^\p{L}\p{Nd}]+|(?<=\p{Ll})(?=\p{Lu})|(?<=\p{Lu})(?=\p{Lu}\p{Ll})|(?<=\p{L})(?=\p{Nd})|(?<=\p{Nd})(?=\p{L})");

        #region MATCHING
        public static bool IsWheelName(string objectName)
        {
            return HasAnyName(objectName, WheelNames) && !HasAnyName(objectName, NotWheelNames);
        }

        public static bool IsSteeringWheelName(string objectName)
        {
            return HasAnyName(objectName, SteeringWheelNames);
        }

        public static bool IsPedalBarName(string objectName)
        {
            return HasAnyName(objectName, PedalBarNames);
        }

        public static bool IsPedalName(string objectName, JUNameSide side)
        {
            if (!HasAnyName(objectName, PedalNames) || IsPedalBarName(objectName)) return false;

            GetNamePosition(objectName, out _, out JUNameSide nameSide);
            return nameSide == side;
        }

        public static bool IsTailName(string objectName)
        {
            return HasAnyName(objectName, TailNames) && !HasAnyName(objectName, NotTailNames);
        }

        public static bool IsFrontForkName(string objectName)
        {
            if (IsSteeringWheelName(objectName)) return false;
            if (HasAnyName(objectName, ForkNames)) return true;

            GetNamePosition(objectName, out JUNameAxle axle, out _);
            return axle == JUNameAxle.Front && HasAnyName(objectName, SuspensionNames);
        }

        public static bool IsSwingarmName(string objectName)
        {
            if (HasAnyName(objectName, SwingarmNames)) return true;

            GetNamePosition(objectName, out JUNameAxle axle, out _);
            return axle == JUNameAxle.Rear && HasAnyName(objectName, SuspensionNames);
        }

        public static bool HasAnyName(string objectName, HashSet<string> names)
        {
            List<string> words = SplitWords(objectName);

            foreach (string word in words)
            {
                if (names.Contains(word)) return true;
            }

            string compactName = string.Concat(words);

            foreach (string name in names)
            {
                if (name.Length >= MinPartialNameLength && compactName.Contains(name)) return true;
            }

            return false;
        }

        public static void GetNamePosition(string objectName, out JUNameAxle axle, out JUNameSide side)
        {
            axle = JUNameAxle.Unknown;
            side = JUNameSide.Unknown;

            foreach (string word in SplitWords(objectName))
            {
                string positionWords = PositionCodes.TryGetValue(word, out string codeWords) ? codeWords : word;

                foreach (string positionWord in positionWords.Split(' '))
                {
                    if (FrontNames.Contains(positionWord)) axle = JUNameAxle.Front;
                    else if (RearNames.Contains(positionWord)) axle = JUNameAxle.Rear;
                    else if (LeftNames.Contains(positionWord)) side = JUNameSide.Left;
                    else if (RightNames.Contains(positionWord)) side = JUNameSide.Right;
                }
            }
        }

        public static List<string> SplitWords(string objectName)
        {
            List<string> words = new List<string>();

            foreach (string word in WordSplitter.Split(RemoveAccents(objectName)))
            {
                if (word.Length > 0) words.Add(word.ToLowerInvariant());
            }

            return words;
        }

        private static string RemoveAccents(string text)
        {
            StringBuilder builder = new StringBuilder(text.Length);

            foreach (char character in text.Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark) builder.Append(character);
            }

            return builder.ToString().Normalize(NormalizationForm.FormC);
        }
        #endregion
    }
}

#endif
