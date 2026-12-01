﻿using System.Text.RegularExpressions;
using TeaPie.Templating;

namespace TeaPie.Http.Parsing;

internal sealed class TemplateDirectiveLineParser : ILineParser
{
    public bool CanParse(string line, HttpParsingContext context)
        => Regex.IsMatch(line, TemplateDirective.Pattern);

    public void Parse(string line, HttpParsingContext context)
    {
    }
}
