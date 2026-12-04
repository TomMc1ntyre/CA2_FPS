using UnityEngine;


  public class Villain : Character
{
    public Weapon weapon;

    //Constructor  1 of base class with name parameter
    public Villain(string name, Weapon weapon): base(name)
    {
        //example of Composition
        this.weapon = weapon;
    }

    //Constructor 2 of base class 
    public Villain(string name) : base(name)
    {

    }

    //Polymorphism. This child class overrides its parent class method. 
    public override void PrintStatsInfo()
    {
        Debug.LogFormat("My name is {0} and I will annihilate you  with my fearsome {1}!", name, weapon.name);
    }
    
}
