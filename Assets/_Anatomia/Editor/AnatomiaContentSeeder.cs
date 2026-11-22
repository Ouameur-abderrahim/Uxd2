using System.Collections.Generic;
using Anatomia.Anatomy;
using Anatomia.Core;
using Anatomia.Education;
using UnityEditor;
using UnityEngine;

namespace Anatomia.EditorTools
{
    /// <summary>
    /// Creates the educational content assets (organs, systems, learning cards, quiz) under
    /// Assets/_Anatomia/Data. Existing assets are NOT overwritten unless <c>force</c> is true,
    /// so edits made in the Inspector are preserved. Source of truth after seeding = the assets.
    /// Texts are written for 10–15 year olds, French first, English provided.
    /// </summary>
    public static class AnatomiaContentSeeder
    {
        public const string DataRoot = "Assets/_Anatomia/Data";
        public const string CatalogPath = DataRoot + "/SystemCatalog.asset";

        static LocalizedText T(string fr, string en) => new LocalizedText(fr, en);

        [MenuItem("Anatomia/Content/Seed Content (keep existing)", priority = 20)]
        public static void SeedMenu() => Seed(false);

        [MenuItem("Anatomia/Content/Re-seed Content (overwrite)", priority = 21)]
        public static void ReseedMenu()
        {
            if (EditorUtility.DisplayDialog("Anatomia", "Overwrite all organ, system and quiz assets with the default content?", "Overwrite", "Cancel"))
                Seed(true);
        }

        public static AnatomyCatalog Seed(bool force)
        {
            EnsureFolder(DataRoot + "/Organs");
            EnsureFolder(DataRoot + "/Systems");
            EnsureFolder(DataRoot + "/Quiz");

            var organs = SeedOrgans(force);
            var quiz = SeedQuiz(organs, force);
            var catalog = SeedSystems(organs, quiz, force);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Anatomia] Content seeded ({organs.Count} organs, {quiz.questions.Count} quiz questions, {catalog.systems.Count} systems).");
            return catalog;
        }

        // ------------------------------------------------------------------ organs
        public static readonly string[] OrganIds =
            { "trachea", "bronchi", "lung_right", "lung_left", "diaphragm", "ribs", "costal_cartilage", "sternum", "spine" };

        static Dictionary<string, OrganData> SeedOrgans(bool force)
        {
            var d = new Dictionary<string, OrganData>();

            d["trachea"] = Organ("trachea", force, o =>
            {
                o.displayName = T("Trachée", "Trachea");
                o.latinName = "Trachea";
                o.layer = AnatomyLayer.Airways;
                o.color = new Color(0.56f, 0.80f, 0.95f);
                o.description = T(
                    "La trachée est un tube d'environ 12 cm de long et 2 cm de large, placé devant l'œsophage. Elle est renforcée par 16 à 20 anneaux de cartilage en forme de C.",
                    "The trachea (windpipe) is a tube about 12 cm long and 2 cm wide, in front of the oesophagus. It is reinforced by 16 to 20 C-shaped rings of cartilage.");
                o.function = T(
                    "Elle conduit l'air du larynx jusqu'aux bronches. Ses anneaux l'empêchent de s'aplatir, et ses cils recouverts de mucus piègent les poussières et les microbes.",
                    "It carries air from the larynx down to the bronchi. Its rings stop it from collapsing, and its mucus-covered cilia trap dust and germs.");
                o.funFact = T(
                    "Quand tu tousses, l'air peut sortir de ta trachée à près de 100 km/h !",
                    "When you cough, air can rush out of your trachea at nearly 100 km/h!");
                o.breathingRole = T("L'air y passe dans les deux sens à chaque respiration.", "Air flows through it both ways with every breath.");
            });

            d["bronchi"] = Organ("bronchi", force, o =>
            {
                o.displayName = T("Bronches", "Bronchi");
                o.latinName = "Bronchi";
                o.layer = AnatomyLayer.Airways;
                o.color = new Color(0.40f, 0.66f, 0.95f);
                o.description = T(
                    "Au bas de la trachée, à un endroit appelé la carène, l'air se partage entre deux bronches principales, une pour chaque poumon. Elles se divisent ensuite comme les branches d'un arbre : c'est l'arbre bronchique.",
                    "At the bottom of the trachea, at a point called the carina, air splits into two main bronchi, one for each lung. They then divide like the branches of a tree: the bronchial tree.");
                o.function = T(
                    "Elles distribuent l'air dans toutes les parties des poumons, jusqu'aux bronchioles puis aux alvéoles.",
                    "They deliver air to every part of the lungs, down to the bronchioles and then the alveoli.");
                o.funFact = T(
                    "La bronche droite est plus large et plus verticale que la gauche : un objet avalé de travers y tombe donc plus souvent.",
                    "The right bronchus is wider and more vertical than the left one, so an object swallowed the wrong way usually ends up there.");
                o.breathingRole = T("Elles s'allongent un peu quand les poumons se gonflent.", "They stretch slightly as the lungs inflate.");
            });

            d["lung_right"] = Organ("lung_right", force, o =>
            {
                o.displayName = T("Poumon droit", "Right lung");
                o.latinName = "Pulmo dexter";
                o.layer = AnatomyLayer.Lungs;
                o.color = new Color(0.94f, 0.53f, 0.57f);
                o.description = T(
                    "Le poumon droit a trois lobes : supérieur, moyen et inférieur. Il est un peu plus gros mais plus court que le gauche, car le foie se trouve juste en dessous.",
                    "The right lung has three lobes: superior, middle and inferior. It is a bit bigger but shorter than the left lung, because the liver sits just below it.");
                o.function = T(
                    "Dans ses alvéoles, l'oxygène de l'air passe dans le sang et le dioxyde de carbone en sort : c'est l'échange gazeux.",
                    "In its alveoli, oxygen from the air passes into the blood and carbon dioxide leaves it: this is gas exchange.");
                o.funFact = T(
                    "Tes poumons contiennent des centaines de millions d'alvéoles. Étalées, elles couvriraient environ 70 m², la surface d'un grand appartement !",
                    "Your lungs hold hundreds of millions of alveoli. Spread out, they would cover about 70 m², the floor of a large apartment!");
                o.breathingRole = T("Il suit les mouvements du diaphragme et des côtes : il se gonfle à l'inspiration.", "It follows the diaphragm and ribs: it inflates when you breathe in.");
            });

            d["lung_left"] = Organ("lung_left", force, o =>
            {
                o.displayName = T("Poumon gauche", "Left lung");
                o.latinName = "Pulmo sinister";
                o.layer = AnatomyLayer.Lungs;
                o.color = new Color(0.91f, 0.47f, 0.55f);
                o.description = T(
                    "Le poumon gauche n'a que deux lobes, supérieur et inférieur. Il est plus petit pour laisser de la place au cœur : on y voit une encoche, l'incisure cardiaque.",
                    "The left lung has only two lobes, superior and inferior. It is smaller to make room for the heart: you can see a notch called the cardiac notch.");
                o.function = T(
                    "Comme le poumon droit, il apporte l'oxygène au sang et rejette le dioxyde de carbone. Une fine enveloppe, la plèvre, l'aide à glisser à chaque respiration.",
                    "Like the right lung, it brings oxygen to the blood and gets rid of carbon dioxide. A thin covering, the pleura, helps it glide with every breath.");
                o.funFact = T(
                    "Grâce à l'air qu'ils contiennent, les poumons sont les seuls organes capables de flotter sur l'eau.",
                    "Because of the air inside them, the lungs are the only organs that can float on water.");
                o.breathingRole = T("Il se gonfle à l'inspiration et se vide à l'expiration.", "It inflates when you breathe in and empties when you breathe out.");
            });

            d["diaphragm"] = Organ("diaphragm", force, o =>
            {
                o.displayName = T("Diaphragme", "Diaphragm");
                o.latinName = "Diaphragma";
                o.layer = AnatomyLayer.Muscles;
                o.color = new Color(0.78f, 0.31f, 0.28f);
                o.description = T(
                    "Le diaphragme est un grand muscle en forme de dôme qui sépare le thorax (en haut) de l'abdomen (en bas). Il s'attache aux côtes, au sternum et à la colonne vertébrale.",
                    "The diaphragm is a large dome-shaped muscle that separates the chest (above) from the abdomen (below). It is attached to the ribs, the sternum and the spine.");
                o.function = T(
                    "C'est le principal muscle de la respiration. En se contractant, il s'aplatit et descend : la cage thoracique s'agrandit et l'air entre dans les poumons.",
                    "It is the main breathing muscle. When it contracts, it flattens and moves down: the chest gets bigger and air flows into the lungs.");
                o.funFact = T(
                    "Le hoquet ? C'est une contraction brusque et involontaire de ton diaphragme !",
                    "Hiccups? They are sudden, involuntary contractions of your diaphragm!");
                o.breathingRole = T("Inspiration : il se contracte et descend. Expiration : il se relâche et remonte.", "Breathing in: it contracts and moves down. Breathing out: it relaxes and moves up.");
            });

            d["ribs"] = Organ("ribs", force, o =>
            {
                o.displayName = T("Côtes", "Ribs");
                o.latinName = "Costae";
                o.layer = AnatomyLayer.Skeleton;
                o.color = new Color(0.93f, 0.90f, 0.82f);
                o.description = T(
                    "Tu as 12 paires de côtes. Les 7 premières sont les « vraies côtes », reliées directement au sternum ; les 8e, 9e et 10e sont les « fausses côtes » ; les 11e et 12e sont « flottantes ».",
                    "You have 12 pairs of ribs. The first 7 are \"true ribs\", joined directly to the sternum; the 8th, 9th and 10th are \"false ribs\"; the 11th and 12th are \"floating ribs\".");
                o.function = T(
                    "Elles forment la cage thoracique qui protège le cœur et les poumons. Grâce aux muscles intercostaux, elles se soulèvent quand tu inspires.",
                    "They form the rib cage that protects the heart and lungs. Thanks to the intercostal muscles, they lift up when you breathe in.");
                o.funFact = T(
                    "Tes côtes bougent plus de 20 000 fois par jour, à chaque respiration !",
                    "Your ribs move more than 20,000 times a day, with every breath!");
                o.breathingRole = T("Elles pivotent sur la colonne et se soulèvent, comme l'anse d'un seau.", "They pivot on the spine and lift up, like the handle of a bucket.");
            });

            d["costal_cartilage"] = Organ("costal_cartilage", force, o =>
            {
                o.displayName = T("Cartilages costaux", "Costal cartilages");
                o.latinName = "Cartilagines costales";
                o.layer = AnatomyLayer.Skeleton;
                o.color = new Color(0.63f, 0.79f, 0.88f);
                o.description = T(
                    "Ce sont des bandes de cartilage qui prolongent l'avant des côtes et les relient au sternum.",
                    "These are bands of cartilage that extend the front of the ribs and connect them to the sternum.");
                o.function = T(
                    "Souples, ils permettent à la cage thoracique de s'agrandir quand tu respires, tout en restant solide.",
                    "Being flexible, they let the rib cage expand when you breathe while keeping it strong.");
                o.funFact = T(
                    "Avec l'âge, les cartilages costaux durcissent peu à peu : la cage thoracique devient moins souple.",
                    "With age, costal cartilages slowly harden, so the rib cage becomes less flexible.");
                o.breathingRole = T("Ils se plient légèrement pour suivre les côtes.", "They bend slightly to follow the ribs.");
            });

            d["sternum"] = Organ("sternum", force, o =>
            {
                o.displayName = T("Sternum", "Sternum");
                o.latinName = "Sternum";
                o.layer = AnatomyLayer.Skeleton;
                o.color = new Color(0.93f, 0.90f, 0.82f);
                o.description = T(
                    "Le sternum est un os plat au milieu de ta poitrine. Il a trois parties : le manubrium en haut, le corps au milieu et le processus xiphoïde en bas.",
                    "The sternum (breastbone) is a flat bone in the middle of your chest. It has three parts: the manubrium at the top, the body in the middle and the xiphoid process at the bottom.");
                o.function = T(
                    "Il protège le cœur et sert d'attache aux côtes. Pendant l'inspiration, il avance et monte légèrement.",
                    "It protects the heart and anchors the ribs. When you breathe in, it moves slightly forward and up.");
                o.funFact = T(
                    "Chez l'adulte, le sternum mesure environ 17 cm de long.",
                    "In adults, the sternum is about 17 cm long.");
                o.breathingRole = T("Il avance et monte, comme la poignée d'une pompe.", "It moves forward and up, like a pump handle.");
            });

            d["spine"] = Organ("spine", force, o =>
            {
                o.displayName = T("Vertèbres thoraciques", "Thoracic vertebrae");
                o.latinName = "Vertebrae thoracicae";
                o.layer = AnatomyLayer.Skeleton;
                o.color = new Color(0.86f, 0.84f, 0.74f);
                o.description = T(
                    "Les 12 vertèbres thoraciques (T1 à T12) forment la partie de la colonne vertébrale située derrière le thorax. Chacune s'articule avec une paire de côtes.",
                    "The 12 thoracic vertebrae (T1 to T12) form the part of the spine behind the chest. Each one connects with a pair of ribs.");
                o.function = T(
                    "Elles soutiennent le corps, protègent la moelle épinière et servent de pivot aux côtes.",
                    "They support the body, protect the spinal cord and act as a pivot for the ribs.");
                o.funFact = T(
                    "Ta colonne compte environ 33 vertèbres, mais seules les 12 thoraciques portent des côtes.",
                    "Your spine has about 33 vertebrae, but only the 12 thoracic ones carry ribs.");
                o.breathingRole = T("Elles restent fixes : les côtes pivotent sur elles.", "They stay still: the ribs pivot on them.");
            });

            return d;
        }

        static OrganData Organ(string id, bool force, System.Action<OrganData> fill)
        {
            string path = $"{DataRoot}/Organs/Organ_{id}.asset";
            var o = AssetDatabase.LoadAssetAtPath<OrganData>(path);
            bool create = o == null;
            if (create) o = ScriptableObject.CreateInstance<OrganData>();
            if (create || force)
            {
                o.id = id;
                o.system = AnatomySystemId.Respiratory;
                fill(o);
                if (create) AssetDatabase.CreateAsset(o, path);
                EditorUtility.SetDirty(o);
            }
            return o;
        }

        // ------------------------------------------------------------------ quiz
        static QuizQuestion Mcq(string fr, string en, int correct, LocalizedText explanation, params LocalizedText[] options)
            => new QuizQuestion { type = QuestionType.MultipleChoice, prompt = T(fr, en), options = new List<LocalizedText>(options), correctIndex = correct, explanation = explanation };

        static QuizQuestion Identify(string fr, string en, OrganData target, LocalizedText explanation)
            => new QuizQuestion { type = QuestionType.Identify, prompt = T(fr, en), targetOrgan = target, explanation = explanation };

        static QuizData SeedQuiz(Dictionary<string, OrganData> o, bool force)
        {
            string path = DataRoot + "/Quiz/Quiz_Respiratory.asset";
            var q = AssetDatabase.LoadAssetAtPath<QuizData>(path);
            bool create = q == null;
            if (!create && !force) return q;
            if (create) q = ScriptableObject.CreateInstance<QuizData>();
            q.id = "respiratory";
            q.title = T("Quiz : la respiration", "Quiz: breathing");
            q.questions = new List<QuizQuestion>
            {
                Mcq("Quel muscle est le principal moteur de la respiration ?", "Which muscle is the main engine of breathing?", 0,
                    T("Le diaphragme se contracte à chaque inspiration et fait entrer l'air dans les poumons.", "The diaphragm contracts with every breath in and draws air into the lungs."),
                    T("Le diaphragme", "The diaphragm"), T("Le cœur", "The heart"), T("Le biceps", "The biceps"), T("L'estomac", "The stomach")),
                Mcq("Combien de lobes possède le poumon droit ?", "How many lobes does the right lung have?", 1,
                    T("Le poumon droit a 3 lobes ; le gauche n'en a que 2, pour laisser de la place au cœur.", "The right lung has 3 lobes; the left lung has only 2, to make room for the heart."),
                    T("2", "2"), T("3", "3"), T("4", "4"), T("5", "5")),
                Mcq("Que se passe-t-il pendant l'inspiration ?", "What happens when you breathe in?", 0,
                    T("Le diaphragme descend et les côtes montent : la cage thoracique s'agrandit et l'air entre.", "The diaphragm moves down and the ribs lift: the chest gets bigger and air flows in."),
                    T("Le diaphragme descend et les côtes se soulèvent", "The diaphragm moves down and the ribs lift"),
                    T("Le diaphragme monte et les côtes descendent", "The diaphragm moves up and the ribs go down"),
                    T("Les poumons rapetissent", "The lungs get smaller"),
                    T("La trachée se ferme", "The trachea closes")),
                Mcq("Quel gaz passe de l'air vers le sang dans les alvéoles ?", "Which gas passes from the air into the blood in the alveoli?", 0,
                    T("L'oxygène entre dans le sang ; le dioxyde de carbone, lui, en sort et est expiré.", "Oxygen enters the blood; carbon dioxide leaves it and is breathed out."),
                    T("L'oxygène", "Oxygen"), T("Le dioxyde de carbone", "Carbon dioxide"), T("L'azote", "Nitrogen"), T("L'hélium", "Helium")),
                Mcq("Combien de paires de côtes possède le corps humain ?", "How many pairs of ribs does the human body have?", 1,
                    T("12 paires, soit 24 côtes : 7 vraies, 3 fausses et 2 flottantes de chaque côté.", "12 pairs, so 24 ribs: 7 true, 3 false and 2 floating on each side."),
                    T("10", "10"), T("12", "12"), T("14", "14"), T("24", "24")),
                Mcq("Pourquoi le poumon gauche est-il plus petit que le droit ?", "Why is the left lung smaller than the right lung?", 0,
                    T("Le cœur est légèrement décalé vers la gauche : le poumon gauche a même une encoche, l'incisure cardiaque.", "The heart sits slightly to the left: the left lung even has a notch, the cardiac notch."),
                    T("Pour laisser de la place au cœur", "To make room for the heart"),
                    T("Parce qu'il travaille moins", "Because it works less"),
                    T("Parce que le foie est à gauche", "Because the liver is on the left"),
                    T("Il n'est pas plus petit", "It is not smaller")),
                Mcq("À quoi servent les anneaux de cartilage de la trachée ?", "What are the cartilage rings of the trachea for?", 2,
                    T("Ils gardent la trachée bien ouverte pour que l'air passe toujours.", "They keep the trachea open so that air can always pass."),
                    T("À fabriquer de l'air", "To make air"), T("À digérer les aliments", "To digest food"),
                    T("À l'empêcher de s'aplatir", "To stop it from collapsing"), T("À faire battre le cœur", "To make the heart beat")),
                Identify("Défi : touche le diaphragme sur le modèle.", "Challenge: tap the diaphragm on the model.", o["diaphragm"],
                    T("Le diaphragme est le grand muscle en forme de dôme situé sous les poumons.", "The diaphragm is the large dome-shaped muscle below the lungs.")),
                Identify("Défi : touche la trachée sur le modèle.", "Challenge: tap the trachea on the model.", o["trachea"],
                    T("La trachée est le tube annelé tout en haut du thorax, au-dessus des bronches.", "The trachea is the ringed tube at the very top of the chest, above the bronchi.")),
                Identify("Défi : touche le poumon gauche. Attention : quand le modèle te fait face, il est du côté droit de ton écran !",
                         "Challenge: tap the left lung. Careful: when the model faces you, it is on the right side of your screen!", o["lung_left"],
                    T("Le poumon gauche a deux lobes et une encoche pour le cœur. En anatomie, « gauche » est toujours la gauche du patient.", "The left lung has two lobes and a notch for the heart. In anatomy, \"left\" always means the patient's left.")),
            };
            if (create) AssetDatabase.CreateAsset(q, path);
            EditorUtility.SetDirty(q);
            return q;
        }

        // ------------------------------------------------------------------ systems
        static AnatomyCatalog SeedSystems(Dictionary<string, OrganData> o, QuizData quiz, bool force)
        {
            var respiratory = SystemAsset(AnatomySystemId.Respiratory, force, s =>
            {
                s.displayName = T("Système respiratoire", "Respiratory system");
                s.description = T(
                    "Poumons, trachée, bronches, diaphragme et cage thoracique : découvre comment l'air entre dans ton corps et comment l'oxygène passe dans ton sang.",
                    "Lungs, trachea, bronchi, diaphragm and rib cage: discover how air gets into your body and how oxygen reaches your blood.");
                s.accentColor = new Color(0.94f, 0.48f, 0.51f);
                s.icon = "lungs";
                s.available = true;
                s.organs = new List<OrganData>();
                foreach (var id in OrganIds) s.organs.Add(o[id]);
                s.quiz = quiz;
                s.learningCards = new List<LearningCard>
                {
                    Card("Le voyage de l'air", "The journey of air",
                        "Chaque jour, tu respires plus de 20 000 fois ! Suis le trajet de l'air, de ta gorge jusqu'au fond de tes poumons.",
                        "Every day, you breathe more than 20,000 times! Follow the path of air from your throat to deep inside your lungs.", null),
                    Card("1. La trachée", "1. The trachea",
                        "L'air entre par le nez ou la bouche, traverse le larynx puis descend dans la trachée, un tube solide renforcé par des anneaux de cartilage.",
                        "Air comes in through your nose or mouth, goes through the larynx, then down the trachea, a sturdy tube reinforced by rings of cartilage.", o["trachea"]),
                    Card("2. Les bronches", "2. The bronchi",
                        "La trachée se divise en deux bronches, une pour chaque poumon. Elles se ramifient en branches de plus en plus fines, comme un arbre à l'envers.",
                        "The trachea splits into two bronchi, one for each lung. They branch into thinner and thinner tubes, like an upside-down tree.", o["bronchi"]),
                    Card("3. Le poumon droit", "3. The right lung",
                        "Au bout des plus petites bronches, des millions d'alvéoles laissent passer l'oxygène dans le sang. Le poumon droit a 3 lobes.",
                        "At the end of the smallest airways, millions of alveoli let oxygen pass into the blood. The right lung has 3 lobes.", o["lung_right"]),
                    Card("4. Le poumon gauche", "4. The left lung",
                        "Le poumon gauche n'a que 2 lobes : il laisse de la place au cœur, logé entre les deux poumons.",
                        "The left lung has only 2 lobes: it makes room for the heart, which sits between the two lungs.", o["lung_left"]),
                    Card("5. Le diaphragme", "5. The diaphragm",
                        "Ce muscle en dôme est le moteur de la respiration. Quand il se contracte, il descend et aspire l'air dans les poumons.",
                        "This dome-shaped muscle is the engine of breathing. When it contracts, it moves down and pulls air into the lungs.", o["diaphragm"]),
                    Card("6. La cage thoracique", "6. The rib cage",
                        "Côtes, cartilages, sternum et vertèbres forment une cage qui protège tes organes. À chaque inspiration, les côtes se soulèvent pour l'agrandir.",
                        "Ribs, cartilages, sternum and vertebrae form a cage that protects your organs. With each breath in, the ribs lift to make it bigger.", o["ribs"]),
                    Card("À toi de jouer !", "Your turn!",
                        "Lance la simulation « Respirer » pour voir tous ces organes bouger ensemble, puis teste tes connaissances avec le quiz.",
                        "Start the \"Breathe\" simulation to see all these organs move together, then test yourself with the quiz.", null),
                };
            });

            var others = new[]
            {
                (AnatomySystemId.Skeletal, "Système squelettique", "Skeletal system", "bone", new Color(0.80f, 0.72f, 0.55f),
                    "Les 206 os de ton corps, ta charpente.", "The 206 bones that frame your body."),
                (AnatomySystemId.Muscular, "Système musculaire", "Muscular system", "muscle", new Color(0.80f, 0.33f, 0.31f),
                    "Plus de 600 muscles pour bouger.", "Over 600 muscles to move."),
                (AnatomySystemId.Cardiovascular, "Système cardiovasculaire", "Cardiovascular system", "heart", new Color(0.86f, 0.24f, 0.32f),
                    "Le cœur et les vaisseaux sanguins.", "The heart and blood vessels."),
                (AnatomySystemId.Digestive, "Système digestif", "Digestive system", "stomach", new Color(0.90f, 0.60f, 0.25f),
                    "Le trajet des aliments.", "The journey of food."),
                (AnatomySystemId.Nervous, "Système nerveux", "Nervous system", "brain", new Color(0.55f, 0.44f, 0.88f),
                    "Le cerveau, la moelle et les nerfs.", "The brain, spinal cord and nerves."),
            };
            var list = new List<AnatomySystemData> { respiratory };
            foreach (var x in others)
            {
                list.Add(SystemAsset(x.Item1, force, s =>
                {
                    s.displayName = T(x.Item2, x.Item3);
                    s.description = T(x.Item6, x.Item7);
                    s.icon = x.Item4;
                    s.accentColor = x.Item5;
                    s.available = false;
                }));
            }

            var catalog = AssetDatabase.LoadAssetAtPath<AnatomyCatalog>(CatalogPath);
            bool create = catalog == null;
            if (create) catalog = ScriptableObject.CreateInstance<AnatomyCatalog>();
            if (create || force)
            {
                catalog.systems = list;
                if (create) AssetDatabase.CreateAsset(catalog, CatalogPath);
                EditorUtility.SetDirty(catalog);
            }
            return catalog;
        }

        static LearningCard Card(string tfr, string ten, string bfr, string ben, OrganData organ)
            => new LearningCard { title = T(tfr, ten), body = T(bfr, ben), organ = organ };

        static AnatomySystemData SystemAsset(AnatomySystemId id, bool force, System.Action<AnatomySystemData> fill)
        {
            string path = $"{DataRoot}/Systems/System_{id}.asset";
            var s = AssetDatabase.LoadAssetAtPath<AnatomySystemData>(path);
            bool create = s == null;
            if (create) s = ScriptableObject.CreateInstance<AnatomySystemData>();
            if (create || force)
            {
                s.id = id;
                fill(s);
                if (create) AssetDatabase.CreateAsset(s, path);
                EditorUtility.SetDirty(s);
            }
            return s;
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
