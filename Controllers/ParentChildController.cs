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
    public class ParentChildController : ControllerBase
    {
        private readonly FamilyTreeDbContext _context;

        public ParentChildController(FamilyTreeDbContext context)
        {
            _context = context;
        }

        // GET: api/ParentChild
        [HttpGet]
        public async Task<ActionResult<IEnumerable<ParentChild>>> GetParentChildren()
        {
            return await _context.ParentChildren.ToListAsync();
        }

        // GET: api/ParentChild/5
        [HttpGet("{id}")]
        public async Task<ActionResult<ParentChild>> GetParentChild(long id)
        {
            var parentChild = await _context.ParentChildren.FindAsync(id);

            if (parentChild == null)
            {
                return NotFound();
            }

            return parentChild;
        }

        // PUT: api/ParentChild/5
        // To protect from overposting attacks, see https://go.microsoft.com/fwlink/?linkid=2123754
        [HttpPut("{id}")]
        public async Task<IActionResult> PutParentChild(long id, ParentChild parentChild)
        {
            if (id != parentChild.ParentId)
            {
                return BadRequest();
            }

            _context.Entry(parentChild).State = EntityState.Modified;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!ParentChildExists(id))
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

        // POST: api/ParentChild
        // To protect from overposting attacks, see https://go.microsoft.com/fwlink/?linkid=2123754
        [HttpPost]
        public async Task<ActionResult<ParentChild>> PostParentChild(ParentChild parentChild)
        {
            _context.ParentChildren.Add(parentChild);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                if (ParentChildExists(parentChild.ParentId))
                {
                    return Conflict();
                }
                else
                {
                    throw;
                }
            }

            return CreatedAtAction("GetParentChild", new { id = parentChild.ParentId }, parentChild);
        }

        // DELETE: api/ParentChild/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteParentChild(long id)
        {
            var parentChild = await _context.ParentChildren.FindAsync(id);
            if (parentChild == null)
            {
                return NotFound();
            }

            _context.ParentChildren.Remove(parentChild);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        private bool ParentChildExists(long id)
        {
            return _context.ParentChildren.Any(e => e.ParentId == id);
        }
    }
}
