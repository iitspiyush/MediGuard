using MediGuard.Detection;

namespace MediGuard.Tests.Detection;

public class PhoneticKeyTests
{
    [Theory]
    [InlineData("PHENAC", "FENAC")]       // PH sounds like F
    [InlineData("CETZINE", "SETZINE")]    // soft C before E/I/Y
    [InlineData("CALPOL", "KALPOL")]      // hard C elsewhere
    [InlineData("DICKSON", "DIKSON")]     // CK
    [InlineData("DIXON", "DIKSON")]       // X as KS
    [InlineData("VOLINI", "WOLINI")]      // V/W merge in Indian English
    [InlineData("ZOLFRESH", "JOLFRESH")]  // Z commonly heard as J
    [InlineData("DHOLO", "DOLO")]         // aspirated consonants
    [InlineData("BHRUFEN", "BRUFEN")]
    [InlineData("NEEMOL", "NIMOL")]       // EE spelling of I
    [InlineData("MOOV", "MUV")]           // OO spelling of U
    [InlineData("ALLEGRA", "ALEGRA")]     // doubled letters
    [InlineData("SINTHA", "SYNTHA")]      // Y as a vowel, TH as T
    [InlineData("QUINOBID", "KUINOBID")]
    [InlineData("ALLAH", "ALA")]          // non-initial H is silent
    public void Spelling_variants_that_sound_alike_get_the_same_key(string first, string second)
    {
        Assert.Equal(PhoneticKey.Encode(first), PhoneticKey.Encode(second));
    }

    [Theory]
    [InlineData("SHELCAL", "SELCAL")]
    [InlineData("CHYMORAL", "KYMORAL")]
    [InlineData("DOLO", "DALO")]
    public void Distinct_sounds_keep_different_keys(string first, string second)
    {
        Assert.NotEqual(PhoneticKey.Encode(first), PhoneticKey.Encode(second));
    }

    [Theory]
    [InlineData("Phenac", "FENAK")]
    [InlineData("Yogaraj", "YOGARAJ")]
    [InlineData("Hifenac", "HIFENAK")]
    public void Produces_readable_keys(string name, string expected)
    {
        Assert.Equal(expected, PhoneticKey.Encode(name));
    }

    [Theory]
    [InlineData("")]
    [InlineData("650")]
    [InlineData("डोलो")]
    public void Returns_empty_when_there_are_no_latin_letters(string name)
    {
        Assert.Equal(string.Empty, PhoneticKey.Encode(name));
    }
}
