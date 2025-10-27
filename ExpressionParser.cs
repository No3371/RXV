using System.Runtime.CompilerServices;

namespace RXV
{
    internal static class ExpressionParser
    {
        private static readonly HashSet<string> RightAssociative = new HashSet<string> { "^" };

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int GetPrecedence(string op)
        {
            switch (op)
            {
                case "+":
                case "-":
                    return 1;
                case "*":
                case "/":
                    return 2;
                case "^":
                    return 3;
                default:
                    return 0;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsRightAssociative(string op) => op == "^";

        public static List<Token> ConvertToRPN(List<Token> tokens)
        {
            var output = new List<Token>();
            var operatorStack = new Stack<Token>();
            var argCountStack = new Stack<int>(); // Track argument counts for functions

            for (int i = 0; i < tokens.Count; i++)
            {
                var token = tokens[i];

                switch (token.Type)
                {
                    case TokenType.Number:
                    case TokenType.Variable:
                        output.Add(token);
                        break;

                    case TokenType.Function:
                    case TokenType.UnaryOperator:
                        // Unary operators and functions have highest precedence, push to stack
                        operatorStack.Push(token);
                        break;

                    case TokenType.Operator:
                        while (operatorStack.Count > 0 &&
                               operatorStack.Peek().Type == TokenType.Operator &&
                               ShouldPopOperator(operatorStack.Peek().StringValue, token.StringValue))
                        {
                            output.Add(operatorStack.Pop());
                        }
                        operatorStack.Push(token);
                        break;

                    case TokenType.LeftParen:
                        operatorStack.Push(token);
                        // Check if previous token was a function - if so, start counting args
                        if (i > 0 && tokens[i - 1].Type == TokenType.Function)
                            argCountStack.Push(1); // Start with 1 arg (will increment on each comma)
                        else
                            argCountStack.Push(-1); // -1 means not a function call
                        break;

                    case TokenType.Comma:
                        // Comma acts as argument separator in functions
                        // Pop operators until we hit left paren
                        while (operatorStack.Count > 0 && operatorStack.Peek().Type != TokenType.LeftParen)
                        {
                            output.Add(operatorStack.Pop());
                        }
                        
                        if (operatorStack.Count == 0 || operatorStack.Peek().Type != TokenType.LeftParen)
                            throw new ExpressionCompileException("Comma outside of function call");
                        
                        // Increment argument count for the current function
                        if (argCountStack.Count > 0 && argCountStack.Peek() > 0)
                        {
                            var count = argCountStack.Pop();
                            argCountStack.Push(count + 1); // Increment count
                        }
                        break;

                    case TokenType.RightParen:
                        bool foundLeftParen = false;
                        while (operatorStack.Count > 0)
                        {
                            var op = operatorStack.Pop();
                            if (op.Type == TokenType.LeftParen)
                            {
                                foundLeftParen = true;
                                break;
                            }
                            output.Add(op);
                        }

                        if (!foundLeftParen)
                            throw new ExpressionCompileException("Mismatched parentheses: missing '('");

                        // Handle function argument count
                        int finalArgCount = 1; // Default to 1 arg
                        if (argCountStack.Count > 0)
                        {
                            var count = argCountStack.Pop();
                            if (count > 0) // This was a function call with args
                                finalArgCount = count;
                            // If count == -1, it was just parentheses (not a function)
                            // If count == 0, function with no args (though this shouldn't happen with our logic)
                        }

                        // Pop functions and unary operators after closing paren
                        if (operatorStack.Count > 0)
                        {
                            if (operatorStack.Peek().Type == TokenType.Function)
                            {
                                var func = operatorStack.Pop();
                                // Update function with actual argument count
                                output.Add(new Token(func.Type, func.StringValue, func.NumericValue, finalArgCount));
                            }
                            else if (operatorStack.Peek().Type == TokenType.UnaryOperator)
                            {
                                output.Add(operatorStack.Pop());
                            }
                        }
                        break;
                }
            }

            while (operatorStack.Count > 0)
            {
                var op = operatorStack.Pop();
                if (op.Type == TokenType.LeftParen)
                    throw new ExpressionCompileException("Mismatched parentheses: missing ')'");
                output.Add(op);
            }

            ValidateRPN(output);
            return output;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool ShouldPopOperator(string stackOp, string newOp)
        {
            int stackPrec = GetPrecedence(stackOp);
            int newPrec = GetPrecedence(newOp);

            if (IsRightAssociative(newOp))
                return stackPrec > newPrec;
            else
                return stackPrec >= newPrec;
        }

        private static void ValidateRPN(List<Token> rpn)
        {
            int operandCount = 0;

            foreach (var token in rpn)
            {
                switch (token.Type)
                {
                    case TokenType.Number:
                    case TokenType.Variable:
                        operandCount++;
                        break;

                    case TokenType.Operator:
                        if (operandCount < 2)
                            throw new ExpressionCompileException(
                                $"Invalid syntax: operator '{token.StringValue}' requires two operands");
                        operandCount--; // Two operands -> one result
                        break;

                    case TokenType.Function:
                        // Functions consume Arity operands and produce one result
                        int arity = token.Arity;
                        if (operandCount < arity)
                            throw new ExpressionCompileException(
                                $"Invalid syntax: function '{token.StringValue}' requires {arity} argument(s), but only {operandCount} available");
                        operandCount -= (arity - 1); // N operands -> one result
                        break;

                    case TokenType.UnaryOperator:
                        if (operandCount < 1)
                            throw new ExpressionCompileException(
                                $"Invalid syntax: unary operator '{token.StringValue}' requires one operand");
                        // One operand -> one result (no change)
                        break;
                }
            }

            if (operandCount != 1)
                throw new ExpressionCompileException("Invalid syntax: expression must evaluate to a single value");
        }

        public static HashSet<string> ExtractDependencies(List<Token> tokens)
        {
            var variables = new HashSet<string>();
            foreach (var token in tokens)
            {
                switch (token.Type)
                {
                    case TokenType.Variable:
                        variables.Add(token.StringValue);
                        break;
                }
            }
            return variables;
        }
    }
}