using System;
using System.Collections.Generic;
using LafadaluFamilyTree.Models;
using System.Linq;
using Microsoft.EntityFrameworkCore;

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
        string Relationship
    );

    public sealed class FamilyRelationsIdentifier {
        // private static readonly List<FamilyPerson> TEMP_TRAVERSED_LIST = new();
        // private static readonly List<FamilyMember> TEMP_TRAVERSED_LIST = new();
        private readonly List<FamilyMember> TEMP_TRAVERSED_LIST = new();
        private readonly List<FamilyRelationshipResult> _results = new();
        private const int Male = 1;
        private const int Female = 2;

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

        // Grandparents and their descendants
        private const int RelationGrandparent =
            RelationParent + RelationParent; // 20
        private const int RelationAuntUncle =
            RelationGrandparent + RelationChild; // 21
        private const int RelationCousin =
            RelationAuntUncle + RelationChild; // 22

        // Great grandparents and their descendants
        private const int RelationGreatGrandparent =
            RelationGrandparent + RelationParent; // 30
        private const int RelationGreatAuntUncle =
            RelationGreatGrandparent + RelationChild; // 31















        // // Parents and their descendants
        // private const int RelationFather =
        //     RelationPaternal + RelationParent; // 110
        // private const int RelationMother =
        //     RelationMaternal + RelationParent; // 210
        // private const int RelationSibling =
        //     RelationFather + RelationChild; // 111
        // private const int RelationGrandchild =
        //     RelationChild + RelationChild; // 2
        // private const int RelationNephewNiece =
        //     RelationSibling + RelationChild; // 112
        // private const int RelationGrandnephewGrandniece =
        //     RelationNephewNiece + RelationChild; // 113
        // private const int RelationGreatGrandnephewGrandniece =
        //     RelationGrandnephewGrandniece + RelationChild; // 114
        // private const int RelationGreatGrandchild =
        //     RelationGrandchild + RelationChild; // 3

        // // Grandparents and their descendants
        // private const int RelationPaternalGrandparent =
        //     RelationFather + RelationParent; // 120
        // private const int RelationMaternalGrandparent =
        //     RelationMother + RelationParent; // 220
        // private const int RelationPaternalAuntUncle =
        //     RelationPaternalGrandparent + RelationChild; // 121
        // private const int RelationPaternalCousin =
        //     RelationPaternalAuntUncle + RelationChild; // 122

        // private const int RelationMaternalAuntUncle =
        //     RelationMaternalGrandparent + RelationChild; // 221
        // private const int RelationMaternalCousin =
        //     RelationMaternalAuntUncle + RelationChild; // 222

        // // Great grandparents and their descendants
        // private const int RelationPaternalGreatGrandparent =
        //     RelationPaternalGrandparent + RelationParent; // 130
        // private const int RelationMaternalGreatGrandparent =
        //     RelationMaternalGrandparent + RelationParent; // 230

        // private const int RelationPaternalGreatAuntUncle =
        //     RelationPaternalGreatGrandparent + RelationChild; // 131
        // private const int RelationMaternalGreatAuntUncle =
        //     RelationMaternalGreatGrandparent + RelationChild; // 231

        // private const int RelationPaternalFirstCousinOnceRemoved =
        //     RelationPaternalGreatGrandparent + RelationChild; // 132
        // private const int RelationMaternalFirstCousinOnceRemoved =
        //     RelationMaternalGreatGrandparent + RelationChild; // 232

        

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

        // private void _Tree_Recurse(FamilyPerson? user, int lineage = 0) {
        // if (user is null || lineage >= 2000)
        //         return;

        //     // Add user to list of relationships.
        //     // Console.WriteLine($"{user.Name} is the {PrintRelationship(user.Gender, lineage)}: {lineage}");
        //     _results.Add(
        //         new FamilyRelationshipResult(
        //             user,
        //             lineage,
        //             PrintRelationship(user.Gender, lineage)
        //         )
        //     );

        //     user.Visited = true;
        //     TEMP_TRAVERSED_LIST.Add(user);

        //     if (user.Father is not null && user.Mother is not null) {
        //         if (!user.Father.Visited && !user.Mother.Visited) {
        //             user.Father.Visited = true;
        //             user.Mother.Visited = true;

        //             if (lineage == 0 || lineage == RelationInLaw) {
        //                 _Tree_Recurse(
        //                     user.Father,
        //                     lineage + RelationFather);

        //                 _Tree_Recurse(
        //                     user.Mother,
        //                     lineage + RelationMother);
        //             }
        //             else {
        //                 _Tree_Recurse(
        //                     user.Father,
        //                     lineage + RelationParent);

        //                 _Tree_Recurse(
        //                     user.Mother,
        //                     lineage + RelationParent);
        //             }
        //         }
        //     }

        //     if (user.Children is not null) {
        //         foreach (var child in user.Children) {
        //             if (!child.Visited) {
        //                 child.Visited = true;

        //                 _Tree_Recurse(
        //                     child,
        //                     lineage + RelationChild);
        //             }
        //         }
        //     }

        //     if (user.Spouse is not null) {
        //         if (!user.Spouse.Visited) {
        //             user.Spouse.Visited = true;

        //             _Tree_Recurse(
        //                 user.Spouse,
        //                 lineage + RelationInLaw);
        //         }
        //     }
        // }
        private void _Tree_Recurse(FamilyMember? user, int lineage = 0) {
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

            var father = user.Parents
                .Select(p => p.Parent)
                .FirstOrDefault(p => p.Gender == GenderEnum.Male);

            var mother = user.Parents
                .Select(p => p.Parent)
                .FirstOrDefault(p => p.Gender == GenderEnum.Female);

            // Checks case where both father and mother are available.
            if (father is not null && mother is not null) {
                if (!father.Visited && !mother.Visited) {
                    father.Visited = true;
                    mother.Visited = true;

                    if (lineage == 0 || lineage == RelationInLaw) {
                        _Tree_Recurse(father, lineage + RelationFather);
                        _Tree_Recurse(mother, lineage + RelationMother);
                    } else {
                        _Tree_Recurse(father, lineage + RelationParent);
                        _Tree_Recurse(mother, lineage + RelationParent);
                    }
                }
            }

            // Checks case where only one parent is available.
            // [To be implemented]

            if (user.Children is not null) {
                foreach (var childRelation in user.Children) {
                    var child = childRelation.Child;
                    if (!child.Visited) {
                        _Tree_Recurse(
                            child,
                            lineage + RelationChild);
                    }
                }
            }

            var spouses = user.MarriageSpouse1s
                 .Select(m => m.Spouse2)
                 .Concat(user.MarriageSpouse2s.Select(m => m.Spouse1));

            foreach (var spouse in spouses) {
                if (!spouse.Visited) {
                    spouse.Visited = true;

                    _Tree_Recurse(
                        spouse,
                        lineage + RelationInLaw);
                }
            }
        }


        public static string PrintRelationship(GenderEnum gender, int lineage) {
            int genderCode = (int)gender;

            // Handle in-law and spouse cases
            string suffix = string.Empty;
            ////////////string prefix = string.Empty;

            if (lineage >= 2 * RelationInLaw) {
                return "Undefined";
            } else if (lineage > RelationInLaw) {
                suffix = "-in-law";
                // lineage -= RelationInLaw;
            } else if (lineage == RelationInLaw) {
                if (genderCode == Male) { return "Husband"; } else { return "Wife"; }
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

                // Great-grandparents and descendants
                // Paternal
                RelationGreatGrandparent => genderCode == Male
                    ? prefix + "Great-Grandfather" + suffix
                    : prefix + "Great-Grandmother" + suffix,

                RelationGreatAuntUncle => genderCode == Male // Great Aunt/Uncle
                    ? prefix + "Great-Uncle" + suffix
                    : prefix + "Great-Aunt" + suffix,

                // Cousin removed relations
                // By the time these checks are done, aunt/uncle and cousin type relations
                // should have already been checked.
                // _ when (lineage % RelationInLaw) == 2 * RelationParent + 3 * RelationChild => "test",


                _ => "Undefined" + suffix
            };

            // OLD implementation:
            // Handle all other family relations types
            // return (lineage % RelationInLaw) switch {
            //     RelationSelf => "Starting point",

            //     // Parents and descendants
            //     RelationFather => "Father" + suffix,
            //     RelationMother => "Mother" + suffix,

            //     RelationSibling => genderCode == Male
            //         ? "Brother" + suffix
            //         : "Sister" + suffix,

            //     RelationChild => genderCode == Male
            //         ? "Son" + suffix
            //         : "Daughter" + suffix,

            //     RelationNephewNiece => genderCode == Male
            //         ? "Nephew" + suffix
            //         : "Niece" + suffix,

            //     RelationGrandchild => genderCode == Male
            //         ? "Grandson" + suffix
            //         : "Granddaughter" + suffix,

            //     RelationGrandnephewGrandniece => genderCode == Male
            //         ? "Grandnephew" + suffix
            //         : "Grandniece" + suffix,

            //     RelationGreatGrandnephewGrandniece => genderCode == Male
            //         ? "Great Grandnephew" + suffix
            //         : "Great Grandniece" + suffix,

            //     // Grandparents and descendants
            //     // Paternal
            //     RelationPaternalGrandparent => genderCode == Male
            //         ? "Paternal Grandfather" + suffix
            //         : "Paternal Grandmother" + suffix,

            //     RelationPaternalAuntUncle => genderCode == Male // Aunt/Uncle
            //         ? "Paternal Uncle" + suffix
            //         : "Paternal Aunt" + suffix,

            //     RelationPaternalCousin => "Paternal Cousin" + suffix,

            //     // Maternal
            //     RelationMaternalAuntUncle => genderCode == Male
            //         ? "Maternal Uncle" + suffix
            //         : "Maternal Aunt" + suffix,

            //     RelationMaternalGrandparent => genderCode == Male
            //         ? "Maternal Grandfather" + suffix
            //         : "Maternal Grandmother" + suffix,

            //     RelationMaternalCousin => "Maternal Cousin" + suffix,

            //     // Great-grandparents and descendants
            //     // Paternal
            //     RelationPaternalGreatGrandparent => genderCode == Male
            //         ? "Paternal Great Grandfather" + suffix
            //         : "Paternal Great Grandmother" + suffix,

            //     RelationPaternalGreatAuntUncle => genderCode == Male // Great Aunt/Uncle
            //         ? "Paternal Great Uncle" + suffix
            //         : "Paternal Great Aunt" + suffix,

            //     // Maternal
            //     RelationMaternalGreatGrandparent => genderCode == Male
            //         ? "Maternal Great Grandfather" + suffix
            //         : "Maternal Great Grandmother" + suffix,

            //     RelationMaternalGreatAuntUncle => genderCode == Male
            //         ? "Maternal Great Uncle" + suffix
            //         : "Maternal Great Aunt" + suffix,

            //     // Cousin removed relations
            //     // By the time these checks are done, aunt/uncle and cousin type relations
            //     // should have already been checked.
            //     _ when (lineage % RelationInLaw) == 2 * RelationParent + 3 * RelationChild => "test",


            //     _ => "Undefined" + suffix
            // };
        }
    }
}