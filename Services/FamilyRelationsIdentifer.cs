using System;
using System.Collections.Generic;
using LafadaluFamilyTree.Models;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;

namespace LAFADALU.Services {
    // public enum GenderEnum {
    //     Male = 1,
    //     Female = 2
    // }

    // public sealed class FamilyPerson {
    //     public int Id { get; set; }
    //     public string Name { get; set; } = string.Empty;
    //     public GenderEnum Gender { get; set; }

    //     public bool Visited { get; set; }

    //     public FamilyPerson? Father { get; set; }
    //     public FamilyPerson? Mother { get; set; }
    //     public FamilyPerson? Spouse { get; set; }

    //     public List<FamilyPerson> Children { get; } = new();
    // }

    public sealed record FamilyRelationshipResult(
        // FamilyPerson Person,
        FamilyMember Person,
        int Lineage,
        string Relationship,
        bool IsAdoptive = false
    );

    public sealed class FamilyRelationsIdentifier {
        // private static readonly List<FamilyPerson> TEMP_TRAVERSED_LIST = new();
        // private static readonly List<FamilyMember> TEMP_TRAVERSED_LIST = new();
        private readonly List<FamilyMember> TEMP_TRAVERSED_LIST = new();
        private readonly List<FamilyRelationshipResult> _results = new();
        private const int Male = 1;
        private const int Female = 2;
        ///////////private const int PathLength = 10000;
        // RelationsInLawIndirect are for relatives by marriage who are not
        // one's own spouse (e.g. sibling's spouse, uncle's spouse, etc.).
        private const int RelationInLawIndirect = 10000;
        private const int RelationInLaw = 1000;
        private const int RelationPaternal = 100;
        private const int RelationMaternal = 200;
        private const int RelationParent = 10;
        private const int RelationChild = 1;
        private const int RelationSelf = 0;

        // Parents and their descendants
        private const int RelationFather =
            RelationPaternal + RelationParent; // 110
        private const int RelationMother =
            RelationMaternal + RelationParent; // 210
        private const int RelationSibling =
            RelationParent + RelationChild; // 11
        private const int RelationGrandchild =
            RelationChild + RelationChild; // 2
        private const int RelationNephewNiece =
            RelationSibling + RelationChild; // 12
        private const int RelationGrandnephewGrandniece =
            RelationNephewNiece + RelationChild; // 13
        private const int RelationGreatGrandnephewGrandniece =
            RelationGrandnephewGrandniece + RelationChild; // 14
        private const int RelationGreatGrandchild =
            RelationGrandchild + RelationChild; // 3
        private const int RelationGreatGreatGrandchild =
            RelationGreatGrandchild + RelationChild; // 4
        // Grandparents and their descendants
        private const int RelationGrandparent =
            RelationParent + RelationParent; // 20
        private const int RelationAuntUncle =
            RelationGrandparent + RelationChild; // 21
        private const int RelationCousin =
            RelationAuntUncle + RelationChild; // 22

        // Great-Grandparents and their descendants
        private const int RelationGreatGrandparent =
            RelationGrandparent + RelationParent; // 30
        private const int RelationGreatAuntUncle =
            RelationGreatGrandparent + RelationChild; // 31
        private const int RelationSecondCousin =
            RelationGreatAuntUncle + RelationChild + RelationChild; // 33
        // Great-Great-Grandparents and their descendants
        private const int RelationGreatGreatGrandparent =
            RelationGreatGrandparent + RelationParent; // 40
        private const int RelationGreatGreatAuntUncle =
            RelationGreatGreatGrandparent + RelationChild; // 41
        private const int RelationThirdCousin =
            RelationGreatGreatAuntUncle + (3 * RelationChild); // 44
        
        /// Traverses the family graph starting at the supplied person.
        /// The result contains the people reached and their encoded lineages.
        // public IReadOnlyList<FamilyRelationshipResult> Tree(FamilyPerson user) {
        public IReadOnlyList<FamilyRelationshipResult> Tree(FamilyMember user) {
            _results.Clear();
            try {
                _Tree_Recurse(user);
                return _results.AsReadOnly();
            }
            finally {
                // Reset the Visited value of each family member visited.
                foreach (var person in TEMP_TRAVERSED_LIST) {
                    person.Visited = false;
                }

                TEMP_TRAVERSED_LIST.Clear();
            }
            // _Tree_Recurse(user);

            // // Reset the visited value of each family member visited to false.
            // foreach (var person in TEMP_TRAVERSED_LIST) {
            //     // Console.WriteLine($"Visited before: {person.Visited}");
            //     person.Visited = false;
            //     // Console.WriteLine($"Visited after: {person.Visited}\n");
            // }
            // TEMP_TRAVERSED_LIST.Clear();
            // return _results.AsReadOnly();
        }

        private void _Tree_Recurse(
            FamilyMember? user,
            int lineage = 0,
            bool isAdoptive = false) {
            //if (user is null || lineage >= 2000)
            if (user is null)
                return;

            // Add user to list of relationships.
            // Console.WriteLine($"{user.Name} is the {PrintRelationship(user.Gender, lineage)}: {lineage}");
            _results.Add(
                new FamilyRelationshipResult(
                    user,
                    lineage,
                    PrintRelationship(user.Gender, lineage),
                    isAdoptive
                )
            );

            user.Visited = true;
            TEMP_TRAVERSED_LIST.Add(user);

            // Traverse if within traversal limit
            if (lineage < RelationInLawIndirect) {
                // 1. Parent traversal
                var fatherRelation = user.Parents
                    .FirstOrDefault(p => p.Parent.Gender == GenderEnum.Male);
                var motherRelation = user.Parents
                    .FirstOrDefault(p => p.Parent.Gender == GenderEnum.Female);
                var father = fatherRelation?.Parent;
                var mother = motherRelation?.Parent;

                // Checks case where both father and mother are available.
                if (father is not null && mother is not null) {
                    if (!father.Visited && !mother.Visited) {
                        father.Visited = true;
                        mother.Visited = true;

                        if (lineage == 0 || lineage == RelationInLaw) {
                            _Tree_Recurse(
                                father,
                                lineage + RelationFather,
                                isAdoptive || fatherRelation!.Type == ParentChildType.Adoptive);
                            _Tree_Recurse(
                                mother,
                                lineage + RelationMother,
                                isAdoptive || motherRelation!.Type == ParentChildType.Adoptive);
                        } else {
                            _Tree_Recurse(
                                father,
                                lineage + RelationParent,
                                isAdoptive || fatherRelation!.Type == ParentChildType.Adoptive);
                            _Tree_Recurse(
                                mother,
                                lineage + RelationParent,
                                isAdoptive || motherRelation!.Type == ParentChildType.Adoptive);
                        }
                    }
                }
                // Checks case where only the father is available.
                else if (father is not null && mother is null) {
                    if (!father.Visited) {
                        father.Visited = true;

                        if (lineage == 0 || lineage == RelationInLaw) {
                            _Tree_Recurse(
                                father,
                                lineage + RelationFather,
                                isAdoptive || fatherRelation!.Type == ParentChildType.Adoptive);
                        } else {
                            _Tree_Recurse(
                                father,
                                lineage + RelationParent,
                                isAdoptive || fatherRelation!.Type == ParentChildType.Adoptive);
                        }
                    }
                }
                // Checks case where only the mother is available.
                else if (father is null && mother is not null) {
                    if (!mother.Visited) {
                        mother.Visited = true;

                        if (lineage == 0 || lineage == RelationInLaw) {
                            _Tree_Recurse(
                                mother,
                                lineage + RelationMother,
                                isAdoptive || motherRelation!.Type == ParentChildType.Adoptive);
                        } else {
                            _Tree_Recurse(
                                mother,
                                lineage + RelationParent,
                                isAdoptive || motherRelation!.Type == ParentChildType.Adoptive);
                        }
                    }
                }

                // 2. Children traversal
                if (user.Children is not null) {
                    foreach (var childRelation in user.Children) {
                        var child = childRelation.Child;
                        if (!child.Visited) {
                            _Tree_Recurse(
                                child,
                                lineage + RelationChild,
                                isAdoptive || childRelation.Type == ParentChildType.Adoptive);
                        }
                    }
                }

                // 3. Spouse traversal
                var spouses = user.MarriageSpouse1s
                    .Select(m => m.Spouse2)
                    .Concat(user.MarriageSpouse2s.Select(m => m.Spouse1));

                foreach (var spouse in spouses) {
                    if (!spouse.Visited) {
                        spouse.Visited = true;

                        // Check if this is one's own spouse
                        // or another relative's sposue
                        if (lineage == RelationSelf) {
                            _Tree_Recurse(
                            spouse,
                            lineage + RelationInLaw,
                            isAdoptive);
                        } else {
                            _Tree_Recurse(
                            spouse,
                            lineage + RelationInLawIndirect,
                            isAdoptive);
                        }
                    }
                }
            }
        }

        public static string PrintRelationship(GenderEnum gender, int lineage) {
            Debug.WriteLine("Lineage: " + lineage); // TEMP
            // Console.WriteLine("Lineage: " + lineage); // TEMP
            int genderCode = (int)gender;

            // Handle in-law and spouse cases
            string suffix = string.Empty;
            ////////////string prefix = string.Empty;

            if (lineage >= 2 * RelationInLawIndirect) {
                return "Undefined";
            } else if ((lineage > RelationInLaw) && lineage < RelationInLawIndirect) {
                suffix = "-in-law";
                // lineage -= RelationInLaw;
            } else if (lineage == RelationInLaw) {
                if (genderCode == Male) { return "Husband"; } else { return "Wife"; }
            }

            // Handle spouses of relatives that are not one's own
            // if ((lineage >= RelationInLawIndirect) && (lineage % 100 != RelationSibling)) {
            if (lineage >= RelationInLawIndirect) {
                // Previous generations
                if (lineage / RelationParent % 10 > lineage % 10)
                    suffix += " (by marriage)";

                // Current and future generations
                else
                    suffix += "-in-law";
            }

            // Handle parents
            if ((lineage % RelationInLaw) == RelationFather) {
                return "Father" + suffix;
            } else if ((lineage % RelationInLaw) == RelationMother) {
                return "Mother" + suffix;
            }

            // Handle Paternal/Maternal if applicable
            string prefix = ((lineage % RelationInLaw) / 100 % 10 * 100) switch {
                RelationPaternal => "Paternal ",
                RelationMaternal => "Maternal ",
                _ => string.Empty
            };
            ////////////////Console.WriteLine($"PREFIX? '{prefix}' ::: {lineage % RelationInLaw} : {(lineage % RelationInLaw) / 100 % 10 * 100}");

            // Handle all other family relations types
            //// return (lineage % RelationInLaw) switch {
            return (lineage % RelationInLaw % RelationPaternal) switch {
                RelationSelf => "Starting point",

                // Parents' descendants
                //// RelationFather => "Father" + suffix,
                //// RelationMother => "Mother" + suffix,

                RelationSibling => genderCode == Male
                    ? "Brother" + suffix
                    : "Sister" + suffix,

                RelationChild => genderCode == Male
                    ? "Son" + suffix
                    : "Daughter" + suffix,

                RelationGrandchild => genderCode == Male
                    ? "Grandson" + suffix
                    : "Granddaughter" + suffix,

                RelationGreatGrandchild => genderCode == Male
                    ? "Great-Grandson" + suffix
                    : "Great-Granddaughter" + suffix,

                RelationGreatGreatGrandchild => genderCode == Male
                    ? "Great-Great-Grandson" + suffix
                    : "Great-Great-Granddaughter" + suffix,

                RelationNephewNiece => genderCode == Male
                    ? "Nephew" + suffix
                    : "Niece" + suffix,

                RelationGrandnephewGrandniece => genderCode == Male
                    ? "Grandnephew" + suffix
                    : "Grandniece" + suffix,

                RelationGreatGrandnephewGrandniece => genderCode == Male
                    ? "Great-Grandnephew" + suffix
                    : "Great-Grandniece" + suffix,

                // Grandparents and descendants
                RelationGrandparent => genderCode == Male
                    ? prefix + "Grandfather" + suffix
                    : prefix + "Grandmother" + suffix,

                RelationAuntUncle => genderCode == Male // Aunt/Uncle
                    ? prefix + "Uncle" + suffix
                    : prefix + "Aunt" + suffix,

                RelationCousin => prefix + "Cousin" + suffix,

                // Great-Grandparents and descendants
                RelationGreatGrandparent => genderCode == Male
                    ? prefix + "Great-Grandfather" + suffix
                    : prefix + "Great-Grandmother" + suffix,

                RelationGreatAuntUncle => genderCode == Male // Great Aunt/Uncle
                    ? prefix + "Great-Uncle" + suffix
                    : prefix + "Great-Aunt" + suffix,

                RelationSecondCousin => prefix + "Second Cousin" + suffix,

                // Great-Great-Grandparents and descendants
                RelationGreatGreatGrandparent => genderCode == Male
                    ? prefix + "Great-Great-Grandfather" + suffix
                    : prefix + "Great-Great-Grandmother" + suffix,

                RelationGreatGreatAuntUncle => genderCode == Male // Great Aunt/Uncle
                    ? prefix + "Great-Great-Uncle" + suffix
                    : prefix + "Great-Great-Aunt" + suffix,

                RelationThirdCousin => prefix + "Third Cousin" + suffix,

                // Cousin removed relations
                // By the time these checks are done, aunt/uncle and cousin type relations
                // should have already been checked.
                _ when IsCousinRemoved(lineage) => GetCousinRemovedName(lineage, prefix, suffix),

                _ => prefix + "Undefined" + suffix
            };
        }

        // Cousin-removal relationship helper methods
        private static bool IsCousinRemoved(int lineage)
        {
            int ancestorCount = (lineage / 10) % 10;
            int descendantCount = lineage % 10;

            return Math.Min(ancestorCount, descendantCount) >= 2
                && ancestorCount != descendantCount;
        }

        private static string GetCousinRemovedName(
            int lineage, string prefix, string suffix)
        {
            int ancestorCount = (lineage / 10) % 10;
            int descendantCount = lineage % 10;

            int degree = Math.Min(ancestorCount, descendantCount) - 1;
            int removed = Math.Abs(ancestorCount - descendantCount);

            string cousin = degree switch
            {
                1 => "First Cousin",
                2 => "Second Cousin",
                3 => "Third Cousin",
                _ => $"{degree}{GetOrdinalSuffix(degree)} Cousin"
            };

            string removal = removed switch
            {
                1 => " Once Removed",
                2 => " Twice Removed",
                _ => $" {removed} Times Removed"
            };

            return prefix + cousin + removal + suffix;
        }

        private static string GetOrdinalSuffix(int number)
        {
            if (number % 100 is >= 11 and <= 13)
                return "th";

            return (number % 10) switch
            {
                1 => "st",
                2 => "nd",
                3 => "rd",
                _ => "th"
            };
        }
    }
}