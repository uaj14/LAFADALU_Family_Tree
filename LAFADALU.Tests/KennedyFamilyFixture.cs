
using LAFADALU.Services;

namespace LAFADALU.Tests.Fixtures;

public class KennedyFamilyFixture
{
    private int _nextId = 1;

    public FamilyRelationsIdentifier Identifier { get; } = new();

    public static readonly DateOnly HistoricalDate =
        new(1963, 11, 22);

    // =====================================================
    // PERSON CREATION AND RELATIONSHIP HELPERS
    // =====================================================

    private FamilyPerson CreatePerson(
        string name,
        PersonGender gender)
    {
        return new FamilyPerson
        {
            Id = _nextId++,
            Name = name,
            Gender = gender
        };
    }

    private void SetSpouses(
        FamilyPerson person1,
        FamilyPerson person2)
    {
        person1.Spouse = person2;
        person2.Spouse = person1;
    }

    private void SetChildren(
        FamilyPerson? parent1,
        FamilyPerson? parent2,
        params FamilyPerson[] children)
    {
        if (parent1 != null)
        {
            foreach (var child in children)
            {
                if (!parent1.Children.Contains(child))
                    parent1.Children.Add(child);
            }
        }

        if (parent2 != null && parent2 != parent1)
        {
            foreach (var child in children)
            {
                if (!parent2.Children.Contains(child))
                    parent2.Children.Add(child);
            }
        }

        foreach (var child in children)
        {
            if (parent1?.Gender == PersonGender.Male)
                child.Father = parent1;

            else if (parent1 != null)
                child.Mother = parent1;

            if (parent2?.Gender == PersonGender.Male)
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

    public KennedyFamilyFixture()
    {
        // -------------------------------------------------
        // Joseph and Rose
        // -------------------------------------------------

        Joseph = CreatePerson(
            "Joseph Patrick Kennedy Sr.",
            PersonGender.Male);

        Rose = CreatePerson(
            "Rose Elizabeth Fitzgerald",
            PersonGender.Female);

        // -------------------------------------------------
        // Their nine children
        // -------------------------------------------------

        JosephJr = CreatePerson(
            "Joseph Patrick Kennedy Jr.",
            PersonGender.Male);

        JFK = CreatePerson(
            "John Fitzgerald Kennedy",
            PersonGender.Male);

        Rosemary = CreatePerson(
            "Rosemary Kennedy",
            PersonGender.Female);

        Kathleen = CreatePerson(
            "Kathleen Agnes Kennedy",
            PersonGender.Female);

        Eunice = CreatePerson(
            "Eunice Kennedy",
            PersonGender.Female);

        Patricia = CreatePerson(
            "Patricia Kennedy",
            PersonGender.Female);

        Robert = CreatePerson(
            "Robert Francis Kennedy",
            PersonGender.Male);

        Jean = CreatePerson(
            "Jean Kennedy",
            PersonGender.Female);

        Edward = CreatePerson(
            "Edward Moore Kennedy",
            PersonGender.Male);

        // -------------------------------------------------
        // JFK and Jacqueline
        // -------------------------------------------------

        Jacqueline = CreatePerson(
            "Jacqueline Lee Bouvier Kennedy",
            PersonGender.Female);

        Arabella = CreatePerson(
            "Arabella Kennedy",
            PersonGender.Female);

        Caroline = CreatePerson(
            "Caroline Bouvier Kennedy",
            PersonGender.Female);

        JohnJr = CreatePerson(
            "John Fitzgerald Kennedy Jr.",
            PersonGender.Male);

        Patrick = CreatePerson(
            "Patrick Bouvier Kennedy",
            PersonGender.Male);

        // -------------------------------------------------
        // Jacqueline's family
        // -------------------------------------------------

        JohnVernouBouvierIII = CreatePerson(
            "John Vernou Bouvier III",
            PersonGender.Male);

        JanetNortonLee = CreatePerson(
            "Janet Norton Lee",
            PersonGender.Female);

        CarolineLeeBouvier = CreatePerson(
            "Caroline Lee Bouvier",
            PersonGender.Female);

        JohnHagyMeyer = CreatePerson(
            "John Hagy Meyer",
            PersonGender.Male);

        JanetBouvier = CreatePerson(
            "Janet Bouvier",
            PersonGender.Female);

        // -------------------------------------------------
        // Siblings' spouses
        // -------------------------------------------------

        SargentShriver = CreatePerson(
            "Robert Sargent Shriver Jr.",
            PersonGender.Male);

        PeterLawford = CreatePerson(
            "Peter Lawford",
            PersonGender.Male);

        Ethel = CreatePerson(
            "Ethel Skakel Kennedy",
            PersonGender.Female);

        StephenSmith = CreatePerson(
            "Stephen Edward Smith",
            PersonGender.Male);

        JoanBennett = CreatePerson(
            "Joan Bennett Kennedy",
            PersonGender.Female);

        // -------------------------------------------------
        // Eunice and Sargent Shriver's children
        // -------------------------------------------------

        RobertShriverIII = CreatePerson(
            "Robert Sargent Shriver III",
            PersonGender.Male);

        MariaShriver = CreatePerson(
            "Maria Owings Shriver",
            PersonGender.Female);

        TimothyShriver = CreatePerson(
            "Timothy Perry Shriver",
            PersonGender.Male);

        // -------------------------------------------------
        // Patricia and Peter Lawford's children
        // -------------------------------------------------

        ChristopherLawford = CreatePerson(
            "Christopher Kennedy Lawford",
            PersonGender.Male);

        SydneyLawford = CreatePerson(
            "Sydney Maleia Lawford",
            PersonGender.Female);

        VictoriaLawford = CreatePerson(
            "Victoria Francis Lawford",
            PersonGender.Female);

        RobinLawford = CreatePerson(
            "Robin Elizabeth Lawford",
            PersonGender.Female);

        // -------------------------------------------------
        // Robert and Ethel's children
        // -------------------------------------------------

        KathleenRFK = CreatePerson(
            "Kathleen Hartington Kennedy",
            PersonGender.Female);

        JosephRFK = CreatePerson(
            "Joseph Patrick Kennedy II",
            PersonGender.Male);

        RobertRFKJr = CreatePerson(
            "Robert Francis Kennedy Jr.",
            PersonGender.Male);

        DavidRFK = CreatePerson(
            "David Anthony Kennedy",
            PersonGender.Male);

        MaryCourtneyRFK = CreatePerson(
            "Mary Courtney Kennedy",
            PersonGender.Female);

        MichaelRFK = CreatePerson(
            "Michael LeMoyne Kennedy",
            PersonGender.Male);

        KerryRFK = CreatePerson(
            "Mary Kerry Kennedy",
            PersonGender.Female);

        ChristopherRFK = CreatePerson(
            "Christopher George Kennedy",
            PersonGender.Male);

        // -------------------------------------------------
        // Jean and Stephen Smith's children
        // -------------------------------------------------

        StephenSmithJr = CreatePerson(
            "Stephen Edward Smith Jr.",
            PersonGender.Male);

        WilliamSmith = CreatePerson(
            "William Kennedy Smith",
            PersonGender.Male);

        // -------------------------------------------------
        // Edward and Joan's children
        // -------------------------------------------------

        KaraKennedy = CreatePerson(
            "Kara Anne Kennedy",
            PersonGender.Female);

        // -------------------------------------------------
        // JFK's paternal grandparents
        // -------------------------------------------------

        PatrickJosephKennedy = CreatePerson(
            "Patrick Joseph Kennedy",
            PersonGender.Male);

        MaryAugustaHickey = CreatePerson(
            "Mary Augusta Hickey",
            PersonGender.Female);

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
