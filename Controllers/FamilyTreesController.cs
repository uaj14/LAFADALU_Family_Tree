using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LafadaluFamilyTree.Data;
using LafadaluFamilyTree.Models;
using LafadaluFamilyTree.Security;
using Microsoft.AspNetCore.Authorization;

namespace LafadaluFamilyTree.Controllers {
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    [ServiceFilter(typeof(TreeMembershipAuthorizationFilter))]
    public class FamilyTreesController : ControllerBase {
        private readonly FamilyTreeDbContext _context;

        public FamilyTreesController(FamilyTreeDbContext context) {
            _context = context;
        }

        // GET: api/FamilyTrees
        [HttpGet]
        public async Task<ActionResult<IEnumerable<FamilyTree>>> GetFamilyTrees(CancellationToken cancellationToken) {
            var userId = TreeMembership.GetUserId(User);
            if (userId is null)
                return Unauthorized();

            return await _context.FamilyTrees
                .Where(tree => _context.UserFamilyTrees.Any(m => m.TreeId == tree.Id && m.UserId == userId.Value))
                .ToListAsync(cancellationToken);
        }

        // GET: api/FamilyTrees/5
        [HttpGet("{id}")]
        public async Task<ActionResult<FamilyTree>> GetFamilyTree(long id, CancellationToken cancellationToken) {
            var familyTree = await _context.FamilyTrees
                .SingleOrDefaultAsync(tree => tree.Id == id, cancellationToken);

            if (familyTree == null) {
                return NotFound();
            }

            return familyTree;
        }

        // PUT: api/FamilyTrees/5
        // To protect from overposting attacks, see https://go.microsoft.com/fwlink/?linkid=2123754
        [HttpPut("{id}")]
        public async Task<IActionResult> PutFamilyTree(long id, FamilyTree familyTree, CancellationToken cancellationToken) {
            if (id != familyTree.Id) {
                return BadRequest();
            }

            var existingTree = await _context.FamilyTrees
                .SingleOrDefaultAsync(tree => tree.Id == id, cancellationToken);
            if (existingTree is null)
                return NotFound();

            existingTree.Name = familyTree.Name;
            existingTree.Description = familyTree.Description;
            await _context.SaveChangesAsync(cancellationToken);

            return NoContent();
        }

        // POST: api/FamilyTrees
        // To protect from overposting attacks, see https://go.microsoft.com/fwlink/?linkid=2123754
        [HttpPost]
        public async Task<ActionResult<FamilyTree>> PostFamilyTree(FamilyTree familyTree, CancellationToken cancellationToken) {
            var userId = TreeMembership.GetUserId(User);
            if (userId is null ||
                !await _context.Users.AnyAsync(user => user.Id == userId.Value, cancellationToken))
                return Unauthorized();

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            var tree = new FamilyTree {
                CreatedBy = userId.Value,
                Name = familyTree.Name,
                Description = familyTree.Description
            };
            _context.FamilyTrees.Add(tree);
            await _context.SaveChangesAsync(cancellationToken);
            await TreeMembership.AddAdminAsync(_context, userId.Value, tree.Id, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return CreatedAtAction("GetFamilyTree", new { id = tree.Id }, tree);
        }

        // DELETE: api/FamilyTrees/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteFamilyTree(long id, CancellationToken cancellationToken) {
            var familyTree = await _context.FamilyTrees
                .SingleOrDefaultAsync(tree => tree.Id == id, cancellationToken);
            if (familyTree == null) {
                return NotFound();
            }

            _context.FamilyTrees.Remove(familyTree);
            await _context.SaveChangesAsync(cancellationToken);

            return NoContent();
        }
    }
}
