using System;
using System.Collections.Generic;

namespace LAFADALU.Services
{
    public enum PersonGender
    {
        Male = 1,
        Female = 2
    }

    public sealed class FamilyPerson
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public PersonGender Gender { get; set; }

        public FamilyPerson? Father { get; set; }
        public FamilyPerson? Mother { get; set; }
        public FamilyPerson? Spouse { get; set; }

        public List<FamilyPerson> Children { get; } = new();
    }

    public sealed record FamilyRelationshipResult(
        FamilyPerson Person,
        int Lineage,
        string Relationship
    );

    public sealed class FamilyRelationsIdentifier
    {
        private const int Male = 1;
        private const int Female = 2;

        private const int RelationInLaw = 1000;
        private const int RelationPaternal = 100;
        private const int RelationMaternal = 200;
        private const int RelationParent = 10;
        private const int RelationChild = 1;
        private const int RelationSelf = 0;

        private const int RelationFather =
            RelationPaternal + RelationParent; // 110

        private const int RelationMother =
            RelationMaternal + RelationParent; // 210

        private const int RelationSibling =
            RelationFather + RelationChild; // 111

        private const int RelationNephewNiece =
            RelationSibling + RelationChild; // 112

        private const int RelationPaternalGrandparent =
            RelationFather + RelationParent; // 120

        private const int RelationMaternalGrandparent =
            RelationMother + RelationParent; // 220

        private const int RelationGrandchild =
            RelationChild + RelationChild; // 2

        private const int RelationGrandnephewGrandniece =
            RelationNephewNiece + RelationChild; // 113

        private const int RelationGreatGrandnephewGrandniece =
            RelationGrandnephewGrandniece + RelationChild; // 114

        private const int RelationPaternalAuntUncle =
            RelationPaternalGrandparent + RelationChild; // 121

        private const int RelationPaternalCousin =
            RelationPaternalAuntUncle + RelationChild; // 122

        private const int RelationMaternalAuntUncle =
            RelationMaternalGrandparent + RelationChild; // 221

        private const int RelationMaternalCousin =
            RelationMaternalAuntUncle + RelationChild; // 222

        /// <summary>
        /// Traverses the family graph starting at the supplied person.
        /// The result contains the people reached and their encoded lineages.
        /// </summary>
        public IReadOnlyList<FamilyRelationshipResult> Identify(
            FamilyPerson startingPerson)
        {
            ArgumentNullException.ThrowIfNull(startingPerson);

            var visited = new HashSet<int>();
            var expanded = new HashSet<int>();
            var results = new List<FamilyRelationshipResult>();

            Traverse(
                startingPerson,
                RelationSelf,
                visited,
                expanded,
                results);

            return results;
        }

        private static void Traverse(
            FamilyPerson? person,
            int lineage,
            HashSet<int> visited,
            HashSet<int> expanded,
            List<FamilyRelationshipResult> results)
        {
            if (person is null || lineage >= 2000)
                return;

            // A person can be marked visited before their recursive
            // call, so visited alone cannot prevent duplicate expansion.
            if (!expanded.Add(person.Id))
                return;

            visited.Add(person.Id);

            results.Add(new FamilyRelationshipResult(
                person,
                lineage,
                GetRelationship(person.Gender, lineage)));

            // Parents: both must exist and both must be unvisited.
            if (person.Father is not null &&
                person.Mother is not null &&
                !visited.Contains(person.Father.Id) &&
                !visited.Contains(person.Mother.Id))
            {
                visited.Add(person.Father.Id);
                visited.Add(person.Mother.Id);

                if (lineage == RelationSelf || lineage == RelationInLaw)
                {
                    Traverse(person.Father, lineage + RelationFather,
                        visited, expanded, results);

                    Traverse(person.Mother, lineage + RelationMother,
                        visited, expanded, results);
                }
                else
                {
                    Traverse(person.Father, lineage + RelationParent,
                        visited, expanded, results);

                    Traverse(person.Mother, lineage + RelationParent,
                        visited, expanded, results);
                }
            }

            // Children
            foreach (var child in person.Children)
            {
                if (!visited.Contains(child.Id))
                {
                    visited.Add(child.Id);

                    Traverse(child, lineage + RelationChild,
                        visited, expanded, results);
                }
            }

            // Spouse
            if (person.Spouse is not null &&
                !visited.Contains(person.Spouse.Id))
            {
                visited.Add(person.Spouse.Id);

                Traverse(person.Spouse, lineage + RelationInLaw,
                    visited, expanded, results);
            }
        }

        
public static string GetRelationship(
    PersonGender gender,
    int lineage)
{
    string suffix = string.Empty;

    if (lineage > RelationInLaw)
    {
        suffix = "-in-law";
        lineage -= RelationInLaw;
    }

    int genderCode = (int)gender;

    return lineage switch
    {
        RelationSelf => "Starting point",

        RelationFather => "Father" + suffix,
        RelationMother => "Mother" + suffix,

        RelationSibling => genderCode == Male
            ? "Brother" + suffix
            : "Sister" + suffix,

        RelationChild => genderCode == Male
            ? "Son" + suffix
            : "Daughter" + suffix,

        RelationNephewNiece => genderCode == Male
            ? "Nephew" + suffix
            : "Niece" + suffix,

        RelationGrandchild => genderCode == Male
            ? "Grandson" + suffix
            : "Granddaughter" + suffix,

        RelationGrandnephewGrandniece => genderCode == Male
            ? "Grandnephew" + suffix
            : "Grandniece" + suffix,

        RelationGreatGrandnephewGrandniece => genderCode == Male
            ? "Great Grandnephew" + suffix
            : "Great Grandniece" + suffix,

        RelationInLaw => genderCode == Male
            ? "Husband"
            : "Wife",

        RelationPaternalGrandparent => genderCode == Male
            ? "Paternal Grandfather" + suffix
            : "Paternal Grandmother" + suffix,

        RelationMaternalGrandparent => genderCode == Male
            ? "Maternal Grandfather" + suffix
            : "Maternal Grandmother" + suffix,

        RelationPaternalAuntUncle => genderCode == Male
            ? "Paternal Uncle" + suffix
            : "Paternal Aunt" + suffix,

        RelationPaternalCousin => "Paternal Cousin" + suffix,

        RelationMaternalAuntUncle => genderCode == Male
            ? "Maternal Uncle" + suffix
            : "Maternal Aunt" + suffix,

        RelationMaternalCousin => "Maternal Cousin" + suffix,

        _ => "Undefined" + suffix
    };
}


    }
}