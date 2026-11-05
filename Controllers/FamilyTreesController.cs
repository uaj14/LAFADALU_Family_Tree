using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LafadaluFamilyTree.Data;
using LafadaluFamilyTree.Models;

namespace LafadaluFamilyTree.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class FamilyTreesController : ControllerBase
    {
        private readonly FamilyTreeDbContext _context;

        public FamilyTreesController(FamilyTreeDbContext context)
        {
            _context = context;
        }

        // GET: api/FamilyTrees
        [HttpGet]
        public async Task<ActionResult<IEnumerable<FamilyTree>>> GetFamilyTrees()
        {
            return await _context.FamilyTrees.ToListAsync();
        }

        // GET: api/FamilyTrees/5
        [HttpGet("{id}")]
        public async Task<ActionResult<FamilyTree>> GetFamilyTree(long id)
        {
            var familyTree = await _context.FamilyTrees.FindAsync(id);

            if (familyTree == null)
            {
                return NotFound();
            }

            return familyTree;
        }

        // PUT: api/FamilyTrees/5
        // To protect from overposting attacks, see https://go.microsoft.com/fwlink/?linkid=2123754
        [HttpPut("{id}")]
        public async Task<IActionResult> PutFamilyTree(long id, FamilyTree familyTree)
        {
            if (id != familyTree.Id)
            {
                return BadRequest();
            }

            _context.Entry(familyTree).State = EntityState.Modified;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!FamilyTreeExists(id))
                {
                    return NotFound();
                }
                else
                {
                    throw;
                }
            }

            return NoContent();
        }

        // POST: api/FamilyTrees
        // To protect from overposting attacks, see https://go.microsoft.com/fwlink/?linkid=2123754
        [HttpPost]
        public async Task<ActionResult<FamilyTree>> PostFamilyTree(FamilyTree familyTree)
        {
            _context.FamilyTrees.Add(familyTree);
            await _context.SaveChangesAsync();

            return CreatedAtAction("GetFamilyTree", new { id = familyTree.Id }, familyTree);
        }

        // DELETE: api/FamilyTrees/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteFamilyTree(long id)
        {
            var familyTree = await _context.FamilyTrees.FindAsync(id);
            if (familyTree == null)
            {
                return NotFound();
            }

            _context.FamilyTrees.Remove(familyTree);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        private bool FamilyTreeExists(long id)
        {
            return _context.FamilyTrees.Any(e => e.Id == id);
        }
    }
}
