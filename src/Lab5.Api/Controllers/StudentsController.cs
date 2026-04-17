using Lab5.Data;
using Lab5.Data.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Lab5.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class StudentsController : ControllerBase
{
    private readonly StudentRepository _repository;

    public StudentsController(StudentRepository repository)
    {
        _repository = repository;
    }

    [HttpGet]
    public async Task<ActionResult<List<Student>>> GetAll()
    {
        var students = await _repository.GetAllAsync();
        return Ok(students);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<Student>> GetById(int id)
    {
        var student = await _repository.GetByIdAsync(id);
        if (student == null)
            return NotFound();
        return Ok(student);
    }

    [HttpPost]
    public async Task<ActionResult<Student>> Create([FromBody] Student student)
    {
        await _repository.AddAsync(student);
        return CreatedAtAction(nameof(GetById), new { id = student.Id }, student);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, [FromBody] Student student)
    {
        if (id != student.Id)
            return BadRequest();

        await _repository.UpdateAsync(student);
        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        await _repository.DeleteAsync(id);
        return NoContent();
    }

    [HttpGet("top/{count}")]
    public async Task<ActionResult<List<Student>>> GetTopStudents(int count)
    {
        var students = await _repository.GetTopStudentsAsync(count);
        return Ok(students);
    }

    [HttpPost("seed")]
    public async Task<IActionResult> Seed([FromQuery] int count = 10000)
    {
        await _repository.AddSeedDataAsync(count);
        return Ok(new { Message = $"Successfully seeded {count} students." });
    }
}
