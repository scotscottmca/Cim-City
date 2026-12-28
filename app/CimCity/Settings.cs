sealed class Settings(string dir)
{
    public string Dir => dir;
    public Choice Choice => Choice.Automatic;
    public void Save(Choice choice) { }
}
