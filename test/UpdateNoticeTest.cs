using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
public class UpdateNoticeTest
{
    [TestCase("0.3.1", "0.3.0", true)]
    [TestCase("0.10.0", "0.9.0", true)]
    [TestCase("0.3.0", "0.3.0", false)]
    [TestCase("0.2.9", "0.3.0", false)]
    [TestCase("", "0.3.0", false)]
    [TestCase("<html>", "0.3.0", false)]
    public void OnlyNewerVersionsAreAnnounced(string latest, string current, bool expected) =>
        AssertThat(UpdateNotice.IsNewer(latest, current)).IsEqual(expected);
}
