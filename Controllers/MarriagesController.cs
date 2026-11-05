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
    public class MarriagesController : ControllerBase
    {
        private readonly FamilyTreeDbContext _context;

        public MarriagesController(FamilyTreeDbContext context)
        {
            _context = context;
        }

        // GET: api/Marriages
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Marriage>>> GetMarriages()
        {
            return await _context.Marriages.ToListAsync();
        }

        // GET: api/Marriages/5
        [HttpGet("{id}")]
        public async Task<ActionResult<Marriage>> GetMarriage(long id)
        {
            var marriage = await _context.Marriages.FindAsync(id);

            if (marriage == null)
            {
                return NotFound();
            }

            return marriage;
        }

        // PUT: api/Marriages/5
        // To protect from overposting attacks, see https://go.microsoft.com/fwlink/?linkid=2123754
        [HttpPut("{id}")]
        public async Task<IActionResult> PutMarriage(long id, Marriage marriage)
        {
            if (id != marriage.Spouse1Id)
            {
                return BadRequest();
            }

            _context.Entry(marriage).State = EntityState.Modified;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!MarriageExists(id))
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

        // POST: api/Marriages
        // To protect from overposting attacks, see https://go.microsoft.com/fwlink/?linkid=2123754
        [HttpPost]
        public async Task<ActionResult<Marriage>> PostMarriage(Marriage marriage)
        {
            _context.Marriages.Add(marriage);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                if (MarriageExists(marriage.Spouse1Id))
                {
                    return Conflict();
                }
                else
                {
                    throw;
                }
            }

            return CreatedAtAction("GetMarriage", new { id = marriage.Spouse1Id }, marriage);
        }

        // DELETE: api/Marriages/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteMarriage(long id)
        {
            var marriage = await _context.Marriages.FindAsync(id);
            if (marriage == null)
            {
                return NotFound();
            }

            _context.Marriages.Remove(marriage);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        private bool MarriageExists(long id)
        {
            return _context.Marriages.Any(e => e.Spouse1Id == id);
        }
    }
}
