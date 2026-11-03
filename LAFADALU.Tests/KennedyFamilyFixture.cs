
using LAFADALU.Services;

namespace LAFADALU.Tests.Fixtures;

public class KennedyFamilyFixture {
    private int _nextId = 1;

    public FamilyRelationsIdentifier Identifier { get; } = new();

    public static readonly DateOnly HistoricalDate =
        new(1963, 11, 22);

    // =====================================================
    // PERSON CREATION AND RELATIONSHIP HELPERS
    // =====================================================

    private FamilyPerson CreatePerson(
        string name,
        GenderEnum gender) {
        return new FamilyPerson {
            Id = _nextId++,
            Name = name,
            Gender = gender
        };
    }

    private void SetSpouses(
        FamilyPerson person1,
        FamilyPerson person2) {
        person1.Spouse = person2;
        person2.Spouse = person1;
    }

    private void SetChildren(
        FamilyPerson? parent1,
        FamilyPerson? parent2,
        params FamilyPerson[] children) {
        if (parent1 != null) {
            foreach (var child in children) {
                if (!parent1.Children.Contains(child))
                    parent1.Children.Add(child);
            }
        }

        if (parent2 != null && parent2 != parent1) {
            foreach (var child in children) {
                if (!parent2.Children.Contains(child))
                    parent2.Children.Add(child);
            }
        }

        foreach (var child in children) {
            if (parent1?.Gender == GenderEnum.Male)
                child.Father = parent1;

            else if (parent1 != null)
                child.Mother = parent1;

            if (parent2?.Gender == GenderEnum.Male)
                child.Father = parent2;

            else if (parent2 != null)
                child.Mother = parent2;
        }
    }

    // =====================================================
    // JOSEPH P. KENNEDY SR. AND ROSE FITZGERALD
    // =====================================================

    public FamilyPerson Joseph { get; }
    public FamilyPerson Rose { get; }

    // Their nine children

    public FamilyPerson JosephJr { get; }
    public FamilyPerson JFK { get; }
    public FamilyPerson Rosemary { get; }
    public FamilyPerson Kathleen { get; }
    public FamilyPerson Eunice { get; }
    public FamilyPerson Patricia { get; }
    public FamilyPerson Robert { get; }
    public FamilyPerson Jean { get; }
    public FamilyPerson Edward { get; }

    // =====================================================
    // JFK AND JACQUELINE BOUVIER
    // =====================================================

    public FamilyPerson Jacqueline { get; }

    public FamilyPerson Arabella { get; }
    public FamilyPerson Caroline { get; }
    public FamilyPerson JohnJr { get; }
    public FamilyPerson Patrick { get; }

    // =====================================================
    // JACQUELINE'S FAMILY
    // =====================================================

    public FamilyPerson JohnVernouBouvierIII { get; }
    public FamilyPerson JanetNortonLee { get; }

    public FamilyPerson CarolineLeeBouvier { get; }
    public FamilyPerson JohnHagyMeyer { get; }
    public FamilyPerson JanetBouvier { get; }

    // =====================================================
    // SPOUSES OF JFK'S SIBLINGS
    // =====================================================

    public FamilyPerson SargentShriver { get; }
    public FamilyPerson PeterLawford { get; }
    public FamilyPerson Ethel { get; }
    public FamilyPerson StephenSmith { get; }
    public FamilyPerson JoanBennett { get; }

    // =====================================================
    // EUNICE AND SARGENT SHRIVER'S CHILDREN
    // =====================================================

    public FamilyPerson RobertShriverIII { get; }
    public FamilyPerson MariaShriver { get; }
    public FamilyPerson TimothyShriver { get; }

    // =====================================================
    // PATRICIA AND PETER LAWFORD'S CHILDREN
    // =====================================================

    public FamilyPerson ChristopherLawford { get; }
    public FamilyPerson SydneyLawford { get; }
    public FamilyPerson VictoriaLawford { get; }
    public FamilyPerson RobinLawford { get; }

    // =====================================================
    // ROBERT F. KENNEDY AND ETHEL'S CHILDREN
    // =====================================================

    public FamilyPerson KathleenRFK { get; }
    public FamilyPerson JosephRFK { get; }
    public FamilyPerson RobertRFKJr { get; }
    public FamilyPerson DavidRFK { get; }
    public FamilyPerson MaryCourtneyRFK { get; }
    public FamilyPerson MichaelRFK { get; }
    public FamilyPerson KerryRFK { get; }
    public FamilyPerson ChristopherRFK { get; }

    // =====================================================
    // JEAN AND STEPHEN SMITH'S CHILDREN
    // =====================================================

    public FamilyPerson StephenSmithJr { get; }
    public FamilyPerson WilliamSmith { get; }

    // =====================================================
    // EDWARD AND JOAN'S CHILDREN
    // =====================================================

    public FamilyPerson KaraKennedy { get; }

    // =====================================================
    // JFK'S PATERNAL GRANDPARENTS
    // =====================================================

    public FamilyPerson PatrickJosephKennedy { get; }
    public FamilyPerson MaryAugustaHickey { get; }

    // =====================================================
    // CONSTRUCTOR: BUILD THE FAMILY GRAPH
    // =====================================================

    public KennedyFamilyFixture() {
        // -------------------------------------------------
        // Joseph and Rose
        // -------------------------------------------------

        Joseph = CreatePerson(
            "Joseph Patrick Kennedy Sr.",
            GenderEnum.Male);

        Rose = CreatePerson(
            "Rose Elizabeth Fitzgerald",
            GenderEnum.Female);

        // -------------------------------------------------
        // Their nine children
        // -------------------------------------------------

        JosephJr = CreatePerson(
            "Joseph Patrick Kennedy Jr.",
            GenderEnum.Male);

        JFK = CreatePerson(
            "John Fitzgerald Kennedy",
            GenderEnum.Male);

        Rosemary = CreatePerson(
            "Rosemary Kennedy",
            GenderEnum.Female);

        Kathleen = CreatePerson(
            "Kathleen Agnes Kennedy",
            GenderEnum.Female);

        Eunice = CreatePerson(
            "Eunice Kennedy",
            GenderEnum.Female);

        Patricia = CreatePerson(
            "Patricia Kennedy",
            GenderEnum.Female);

        Robert = CreatePerson(
            "Robert Francis Kennedy",
            GenderEnum.Male);

        Jean = CreatePerson(
            "Jean Kennedy",
            GenderEnum.Female);

        Edward = CreatePerson(
            "Edward Moore Kennedy",
            GenderEnum.Male);

        // -------------------------------------------------
        // JFK and Jacqueline
        // -------------------------------------------------

        Jacqueline = CreatePerson(
            "Jacqueline Lee Bouvier Kennedy",
            GenderEnum.Female);

        Arabella = CreatePerson(
            "Arabella Kennedy",
            GenderEnum.Female);

        Caroline = CreatePerson(
            "Caroline Bouvier Kennedy",
            GenderEnum.Female);

        JohnJr = CreatePerson(
            "John Fitzgerald Kennedy Jr.",
            GenderEnum.Male);

        Patrick = CreatePerson(
            "Patrick Bouvier Kennedy",
            GenderEnum.Male);

        // -------------------------------------------------
        // Jacqueline's family
        // -------------------------------------------------

        JohnVernouBouvierIII = CreatePerson(
            "John Vernou Bouvier III",
            GenderEnum.Male);

        JanetNortonLee = CreatePerson(
            "Janet Norton Lee",
            GenderEnum.Female);

        CarolineLeeBouvier = CreatePerson(
            "Caroline Lee Bouvier",
            GenderEnum.Female);

        JohnHagyMeyer = CreatePerson(
            "John Hagy Meyer",
            GenderEnum.Male);

        JanetBouvier = CreatePerson(
            "Janet Bouvier",
            GenderEnum.Female);

        // -------------------------------------------------
        // Siblings' spouses
        // -------------------------------------------------

        SargentShriver = CreatePerson(
            "Robert Sargent Shriver Jr.",
            GenderEnum.Male);

        PeterLawford = CreatePerson(
            "Peter Lawford",
            GenderEnum.Male);

        Ethel = CreatePerson(
            "Ethel Skakel Kennedy",
            GenderEnum.Female);

        StephenSmith = CreatePerson(
            "Stephen Edward Smith",
            GenderEnum.Male);

        JoanBennett = CreatePerson(
            "Joan Bennett Kennedy",
            GenderEnum.Female);

        // -------------------------------------------------
        // Eunice and Sargent Shriver's children
        // -------------------------------------------------

        RobertShriverIII = CreatePerson(
            "Robert Sargent Shriver III",
            GenderEnum.Male);

        MariaShriver = CreatePerson(
            "Maria Owings Shriver",
            GenderEnum.Female);

        TimothyShriver = CreatePerson(
            "Timothy Perry Shriver",
            GenderEnum.Male);

        // -------------------------------------------------
        // Patricia and Peter Lawford's children
        // -------------------------------------------------

        ChristopherLawford = CreatePerson(
            "Christopher Kennedy Lawford",
            GenderEnum.Male);

        SydneyLawford = CreatePerson(
            "Sydney Maleia Lawford",
            GenderEnum.Female);

        VictoriaLawford = CreatePerson(
            "Victoria Francis Lawford",
            GenderEnum.Female);

        RobinLawford = CreatePerson(
            "Robin Elizabeth Lawford",
            GenderEnum.Female);

        // -------------------------------------------------
        // Robert and Ethel's children
        // -------------------------------------------------

        KathleenRFK = CreatePerson(
            "Kathleen Hartington Kennedy",
            GenderEnum.Female);

        JosephRFK = CreatePerson(
            "Joseph Patrick Kennedy II",
            GenderEnum.Male);

        RobertRFKJr = CreatePerson(
            "Robert Francis Kennedy Jr.",
            GenderEnum.Male);

        DavidRFK = CreatePerson(
            "David Anthony Kennedy",
            GenderEnum.Male);

        MaryCourtneyRFK = CreatePerson(
            "Mary Courtney Kennedy",
            GenderEnum.Female);

        MichaelRFK = CreatePerson(
            "Michael LeMoyne Kennedy",
            GenderEnum.Male);

        KerryRFK = CreatePerson(
            "Mary Kerry Kennedy",
            GenderEnum.Female);

        ChristopherRFK = CreatePerson(
            "Christopher George Kennedy",
            GenderEnum.Male);

        // -------------------------------------------------
        // Jean and Stephen Smith's children
        // -------------------------------------------------

        StephenSmithJr = CreatePerson(
            "Stephen Edward Smith Jr.",
            GenderEnum.Male);

        WilliamSmith = CreatePerson(
            "William Kennedy Smith",
            GenderEnum.Male);

        // -------------------------------------------------
        // Edward and Joan's children
        // -------------------------------------------------

        KaraKennedy = CreatePerson(
            "Kara Anne Kennedy",
            GenderEnum.Female);

        // -------------------------------------------------
        // JFK's paternal grandparents
        // -------------------------------------------------

        PatrickJosephKennedy = CreatePerson(
            "Patrick Joseph Kennedy",
            GenderEnum.Male);

        MaryAugustaHickey = CreatePerson(
            "Mary Augusta Hickey",
            GenderEnum.Female);

        // =================================================
        // BUILD RELATIONSHIPS
        // =================================================

        // Joseph and Rose
        SetSpouses(Joseph, Rose);

        SetChildren(
            Joseph,
            Rose,
            JosephJr,
            JFK,
            Rosemary,
            Kathleen,
            Eunice,
            Patricia,
            Robert,
            Jean,
            Edward);

        // JFK and Jacqueline
        SetSpouses(JFK, Jacqueline);

        SetChildren(
            JFK,
            Jacqueline,
            Arabella,
            Caroline,
            JohnJr,
            Patrick);

        // Jacqueline's parents and siblings
        SetSpouses(
            JohnVernouBouvierIII,
            JanetNortonLee);

        SetChildren(
            JohnVernouBouvierIII,
            JanetNortonLee,
            Jacqueline,
            CarolineLeeBouvier,
            JanetBouvier);

        // Caroline Bouvier and John Hagy Meyer
        SetSpouses(
            CarolineLeeBouvier,
            JohnHagyMeyer);

        // Eunice and Sargent Shriver
        SetSpouses(Eunice, SargentShriver);

        SetChildren(
            Eunice,
            SargentShriver,
            RobertShriverIII,
            MariaShriver,
            TimothyShriver);

        // Patricia and Peter Lawford
        SetSpouses(Patricia, PeterLawford);

        SetChildren(
            Patricia,
            PeterLawford,
            ChristopherLawford,
            SydneyLawford,
            VictoriaLawford,
            RobinLawford);

        // Robert and Ethel
        SetSpouses(Robert, Ethel);

        SetChildren(
            Robert,
            Ethel,
            KathleenRFK,
            JosephRFK,
            RobertRFKJr,
            DavidRFK,
            MaryCourtneyRFK,
            MichaelRFK,
            KerryRFK,
            ChristopherRFK);

        // Jean and Stephen Smith
        SetSpouses(Jean, StephenSmith);

        SetChildren(
            Jean,
            StephenSmith,
            StephenSmithJr,
            WilliamSmith);

        // Edward and Joan
        SetSpouses(Edward, JoanBennett);

        SetChildren(
            Edward,
            JoanBennett,
            KaraKennedy);

        // Patrick and Mary Augusta
        SetSpouses(
            PatrickJosephKennedy,
            MaryAugustaHickey);

        SetChildren(
            PatrickJosephKennedy,
            MaryAugustaHickey,
            Joseph);
    }
}
