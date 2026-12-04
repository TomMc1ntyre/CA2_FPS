using UnityEngine;

// CA2: anything the gun can damage (enemies, the reactor core) implements this interface.
// The gun does not need to know WHAT it hit, only that it can take damage.
// (OOP idea from Chapter 5: polymorphism - different classes, same method.)
public interface IDamageable
{
    void TakeDamage(int amount, Vector3 hitPoint, Vector3 hitDirection);
}
