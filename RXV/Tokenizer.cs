using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace RXV
{
    #region Tokenization

    internal enum TokenType : byte
    {
        Number,
        Variable,
        Function,
        Operator = 16,
        UnaryOperator,
        LeftParen,
        RightParen,
        Comma
    }

    internal record struct Token (TokenType Type, string StringValue, double NumericValue, int Arity)
    {
        // Constructor overload with default Arity = 1
        public Token(TokenType type, string stringValue, double numericValue) 
            : this(type, stringValue, numericValue, 1)
        {
        }

        public override string ToString() => Type == TokenType.Function 
            ? $"{Type}: {StringValue}/{Arity}" 
            : $"{Type}: {StringValue}";
    }

    internal static class Tokenizer
    {
        private static readonly Regex TokenRegex = new Regex(
            @"(\d+\.?\d*(?:[eE][+-]?\d+)?)|([a-zA-Z_][a-zA-Z0-9_]*)|([+\-*/^(),])|(\s+)",
            RegexOptions.Compiled);

        private static readonly HashSet<string> FunctionNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "sqrt", "abs", "sin", "cos", "tan", "asin", "acos", "atan", "atan2",
            "sinh", "cosh", "tanh", "log", "log10", "exp", "floor",
            "ceil", "round", "sign", "min", "max", "pow", "clamp", "step", "rand01"
        };

        public static List<Token> Tokenize(string expression)
        {
            if (string.IsNullOrWhiteSpace(expression))
                throw new ExpressionCompileException("Expression cannot be empty");

            var tokens = new List<Token>();
            var matches = TokenRegex.Matches(expression);
            int lastIndex = 0;

            foreach (Match match in matches)
            {
                if (match.Index != lastIndex)
                    throw new ExpressionCompileException(
                        $"Invalid character at position {lastIndex}: '{expression[lastIndex]}'");

                lastIndex = match.Index + match.Length;

                if (match.Groups[4].Success) // Whitespace
                    continue;

                if (match.Groups[1].Success) // Number
                {
                    if (!double.TryParse(match.Value, out double value))
                        throw new ExpressionCompileException($"Invalid number format: '{match.Value}'");

                    tokens.Add(new Token
                    {
                        Type = TokenType.Number,
                        StringValue = match.Value,
                        NumericValue = value
                    });
                }
                else if (match.Groups[2].Success) // Identifier (variable or function)
                {
                    var name = match.Value;
                    tokens.Add(new Token
                    {
                        Type = FunctionNames.Contains(name) ? TokenType.Function : TokenType.Variable,
                        StringValue = name
                    });
                }
                else if (match.Groups[3].Success) // Operator, parenthesis, or comma
                {
                    var op = match.Value;
                    tokens.Add(new Token
                    {
                        Type = op switch {
                            "(" => TokenType.LeftParen,
                            ")" => TokenType.RightParen,
                            "," => TokenType.Comma,
                            _ => TokenType.Operator
                        },
                        StringValue = op
                    });
                }
            }

            if (lastIndex != expression.Length)
                throw new ExpressionCompileException(
                    $"Invalid character at position {lastIndex}: '{expression[lastIndex]}'");

            return ConvertUnaryOperators(tokens);
        }

        /// <summary>
        /// Converts + and - to unary operators based on context
        /// </summary>
        private static List<Token> ConvertUnaryOperators(List<Token> tokens)
        {
            for (int i = 0; i < tokens.Count; i++)
            {
                if (tokens[i].Type == TokenType.Operator && 
                    (tokens[i].StringValue == "-" || tokens[i].StringValue == "+"))
                {
                    // Check if this is a unary operator
                    bool isUnary = i == 0 || // At start
                                   tokens[i - 1].Type == TokenType.LeftParen ||     // After (
                                   tokens[i - 1].Type == TokenType.Operator ||      // After binary operator
                                   tokens[i - 1].Type == TokenType.UnaryOperator || // After unary operator (for --, +-, etc.)
                                   tokens[i - 1].Type == TokenType.Comma;           // After comma in function calls

                    if (isUnary)
                    {
                        tokens[i] = new Token(TokenType.UnaryOperator, tokens[i].StringValue, 0);
                    }
                }
            }
            return tokens;
        }
    }

    #endregion
}