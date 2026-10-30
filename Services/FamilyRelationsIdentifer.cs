using System;
using System.Collections.Generic;

namespace LAFADALU.Services {
    public enum PersonGender {
        Male = 1,
        Female = 2
    }

    public sealed class FamilyPerson {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public PersonGender Gender { get; set; }

        public bool Visited { get; set; }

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

    public sealed class FamilyRelationsIdentifier {
        private static readonly List<FamilyPerson> TEMP_TRAVERSED_LIST = new();
        private readonly List<FamilyRelationshipResult> _results = new();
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
        public IReadOnlyList<FamilyRelationshipResult> Tree(FamilyPerson user) {
            _results.Clear();
            _Tree_Recurse(user);

            // Reset the visited value of each family member visited to false.
            foreach (var person in TEMP_TRAVERSED_LIST) {
                // Console.WriteLine($"Visited before: {person.Visited}");
                person.Visited = false;
                // Console.WriteLine($"Visited after: {person.Visited}\n");
            }
            TEMP_TRAVERSED_LIST.Clear();
            return _results.AsReadOnly();
        }

        private void _Tree_Recurse(FamilyPerson? user, int lineage = 0) {
            if (user is null || lineage >= 2000)
                return;

            // Add user to list of relationships.
            // Console.WriteLine($"{user.Name} is the {PrintRelationship(user.Gender, lineage)}: {lineage}");
            _results.Add(
                new FamilyRelationshipResult(
                    user,
                    lineage,
                    PrintRelationship(user.Gender, lineage)
                )
            );

            user.Visited = true;
            TEMP_TRAVERSED_LIST.Add(user);

            if (user.Father is not null && user.Mother is not null) {
                if (!user.Father.Visited && !user.Mother.Visited) {
                    user.Father.Visited = true;
                    user.Mother.Visited = true;

                    if (lineage == 0 || lineage == RelationInLaw) {
                        _Tree_Recurse(
                            user.Father,
                            lineage + RelationFather);

                        _Tree_Recurse(
                            user.Mother,
                            lineage + RelationMother);
                    }
                    else {
                        _Tree_Recurse(
                            user.Father,
                            lineage + RelationParent);

                        _Tree_Recurse(
                            user.Mother,
                            lineage + RelationParent);
                    }
                }
            }

            if (user.Children is not null) {
                foreach (var child in user.Children) {
                    if (!child.Visited) {
                        child.Visited = true;

                        _Tree_Recurse(
                            child,
                            lineage + RelationChild);
                    }
                }
            }

            if (user.Spouse is not null) {
                if (!user.Spouse.Visited) {
                    user.Spouse.Visited = true;

                    _Tree_Recurse(
                        user.Spouse,
                        lineage + RelationInLaw);
                }
            }
        }


        public static string PrintRelationship(PersonGender gender, int lineage) {
            int genderCode = (int)gender;

            // Handle in-law and spouse cases
            string suffix = string.Empty;
            if (lineage >= 2 * RelationInLaw) {
                return "Undefined";
            }
            else if (lineage > RelationInLaw) {
                suffix = "-in-law";
                // lineage -= RelationInLaw;
            }
            else if (lineage == RelationInLaw) {
                if (genderCode == Male) { return "Husband"; }
                else { return "Wife"; }
            }

            // Handle all other family relations types
            return (lineage % RelationInLaw) switch {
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