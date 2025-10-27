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
                        // If we're inside a function call and haven't counted arguments yet, set to 1
                        // Need to skip over grouping parens (marked as -1) to find the function's argCount
                        var tempStack = new Stack<int>();
                        while (argCountStack.Count > 0)
                        {
                            var count = argCountStack.Pop();
                            tempStack.Push(count);
                            if (count == 0)
                            {
                                // Found a function with no args counted yet, set to 1
                                tempStack.Pop();
                                tempStack.Push(1);
                                break;
                            }
                            else if (count > 0)
                            {
                                // Already has arguments counted
                                break;
                            }
                            // count == -1, continue searching
                        }
                        // Restore the stack
                        while (tempStack.Count > 0)
                        {
                            argCountStack.Push(tempStack.Pop());
                        }
                        break;

                    case TokenType.Function:
                        operatorStack.Push(token);
                        break;
                    
                    case TokenType.UnaryOperator:
                        operatorStack.Push(token);
                        // If we're inside a function call and haven't counted arguments yet, set to 1
                        // Need to skip over grouping parens (marked as -1) to find the function's argCount
                        tempStack = new Stack<int>();
                        while (argCountStack.Count > 0)
                        {
                            var count = argCountStack.Pop();
                            tempStack.Push(count);
                            if (count == 0)
                            {
                                // Found a function with no args counted yet, set to 1
                                tempStack.Pop();
                                tempStack.Push(1);
                                break;
                            }
                            else if (count > 0)
                            {
                                // Already has arguments counted
                                break;
                            }
                            // count == -1, continue searching
                        }
                        // Restore the stack
                        while (tempStack.Count > 0)
                        {
                            argCountStack.Push(tempStack.Pop());
                        }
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
                        {
                            argCountStack.Push(0); // Start with 0, will be set to 1 when we see first arg
                        }
                        else
                        {
                            argCountStack.Push(-1); // -1 means not a function call
                        }
                        break;

                    case TokenType.Comma:
                        // Comma acts as argument separator in functions
                        // Pop operators until we hit left paren
                        while (operatorStack.Count > 0 && operatorStack.Peek().Type != TokenType.LeftParen)
                        {
                            var popped = operatorStack.Pop();
                            output.Add(popped);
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
                        int finalArgCount = 0;
                        bool isFunctionCall = false;
                        if (argCountStack.Count > 0)
                        {
                            var count = argCountStack.Pop();
                            if (count >= 0) // This was a function call (count >= 0)
                            {
                                finalArgCount = count;
                                isFunctionCall = true;
                            }
                            // If count == -1, it was just parentheses (not a function)
                        }

                        // Pop functions and unary operators after closing paren
                        if (operatorStack.Count > 0)
                        {
                            if (operatorStack.Peek().Type == TokenType.Function && isFunctionCall)
                            {
                                var func = operatorStack.Pop();
                                // Update function with actual argument count
                                var funcWithArity = new Token(func.Type, func.StringValue, func.NumericValue, finalArgCount);
                                output.Add(funcWithArity);
                                
                                // If we're inside another function call and haven't counted arguments yet, set to 1
                                // Need to skip over grouping parens (marked as -1) to find the parent function's argCount
                                tempStack = new Stack<int>();
                                while (argCountStack.Count > 0)
                                {
                                    var count = argCountStack.Pop();
                                    tempStack.Push(count);
                                    if (count == 0)
                                    {
                                        // Found a function with no args counted yet, set to 1
                                        tempStack.Pop();
                                        tempStack.Push(1);
                                        break;
                                    }
                                    else if (count > 0)
                                    {
                                        // Already has arguments counted
                                        break;
                                    }
                                    // count == -1, continue searching
                                }
                                // Restore the stack
                                while (tempStack.Count > 0)
                                {
                                    argCountStack.Push(tempStack.Pop());
                                }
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
            foreach (var t in output)
            {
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
                Console.Write($"Token: {token,-30} | OperandCount before: {operandCount}");
                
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
                        Console.Write($" (arity={arity})");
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