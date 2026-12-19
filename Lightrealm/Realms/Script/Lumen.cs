using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Lightrealm.Realms.Script
{
    // Luminous
    // for (;;), foreach, functions of your own (with recursion); the first syntax (let, and/or/not, for i in a..b) still works.
    // source --Lexer--> tokens --Parser/Compiler--> LumenProgram

    public enum LumenType { Null, Int, Bool, Str, Entity }

    public readonly struct LumenValue : IEquatable<LumenValue>
    {
        public readonly LumenType Type;
        public readonly long Num;
        public readonly string Str;
        LumenValue(LumenType t, long n, string s) { Type = t; Num = n; Str = s; }

        public static readonly LumenValue Null = new(LumenType.Null, 0, null);
        public static readonly LumenValue True = new(LumenType.Bool, 1, null);
        public static readonly LumenValue False = new(LumenType.Bool, 0, null);
        public static LumenValue Int(long n) => new(LumenType.Int, n, null);
        public static LumenValue Bool(bool b) => b ? True : False;
        public static LumenValue String(string s) => new(LumenType.Str, 0, s ?? "");
        public static LumenValue Entity(long id) => id == 0 ? Null : new(LumenType.Entity, id, null);

        public bool Truthy => Type switch
        {
            LumenType.Null => false,
            LumenType.Bool or LumenType.Int => Num != 0,
            LumenType.Str => Str.Length > 0,
            _ => true,
        };

        public override string ToString() => Type switch
        {
            LumenType.Null => "null",
            LumenType.Bool => Num != 0 ? "true" : "false",
            LumenType.Int => Num.ToString(CultureInfo.InvariantCulture),
            LumenType.Str => Str,
            _ => "#" + Num.ToString(CultureInfo.InvariantCulture),
        };

        public bool Equals(LumenValue o) => Type == o.Type && Num == o.Num && string.Equals(Str, o.Str, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is LumenValue v && Equals(v);
        public override int GetHashCode() => HashCode.Combine(Type, Num, Str);
    }

    public sealed class LumenError : Exception
    {
        public int Line, Col;
        public LumenError(string msg, int line = 0, int col = 0) : base(line > 0 ? $"line {line}:{col}: {msg}" : msg) { Line = line; Col = col; }
    }

    public sealed class LumenBudget
    {
        public int Instructions = 250000;
        public int Stack = 512;
        public int Variables = 1024;
        public int StringLength = 10000;
        public int Effects = 512;
        public int CallDepth = 64;
        public static readonly LumenBudget Default = new();
    }

    // the game side: carries out builtins that touch the world
    public interface ILumenHost
    {
        LumenValue Call(string name, LumenValue[] args);
        // From the world's seeded generator (never the clock)
        int Random(int minInclusive, int maxInclusive);
    }

    // builtins

    public sealed record LumenBuiltin(string Name, int MinArgs, int MaxArgs, bool Effect, string Doc);

    public static class LumenBuiltins
    {
        public static readonly LumenBuiltin[] All =
        {
            // pure
            new("min", 2, 2, false, Loc.En("lumen.min_a_b_the_smaller_number")),
            new("max", 2, 2, false, Loc.En("lumen.max_a_b_the_larger_number")),
            new("abs", 1, 1, false, "abs(n)"),
            new("len", 1, 1, false, Loc.En("lumen.len_text_length_of_a_text")),
            new("str", 1, 1, false, Loc.En("lumen.str_v_v_as_text")),
            new("random", 2, 2, false, Loc.En("lumen.random_a_b_a_whole_number")),
            // context and lookups
            new("entity", 1, 1, false, Loc.En("lumen.entity_id_the_thing_the_realm")),
            new("name", 1, 1, false, "name(e)"),
            new("energy", 1, 1, false, "energy(e)"),
            new("maxenergy", 1, 1, false, "maxenergy(e)"),
            new("level", 1, 1, false, "level(e)"),
            new("alive", 1, 1, false, "alive(e)"),
            new("conscious", 1, 1, false, "conscious(e)"),
            new("inparty", 1, 1, false, Loc.En("lumen.inparty_e_one_of_the_players")),
            new("has", 2, 2, false, Loc.En("lumen.has_e_type_carrying_an_item")),
            new("count", 2, 2, false, Loc.En("lumen.count_e_type_how_many_items")),
            new("flag", 1, 1, false, Loc.En("lumen.flag_name_a_realm_flag_null")),
            new("quest", 1, 1, false, Loc.En("lumen.quest_id_inactive_active_or_complete")),
            new("location", 1, 1, false, Loc.En("lumen.location_e_blueprint_id_of_the")),
            // effects (existing mechanics)
            new("say", 1, 1, true, Loc.En("lumen.say_text_a_line_in_the")),
            new("setflag", 2, 2, true, Loc.En("lumen.setflag_name_value")),
            new("heal", 2, 2, true, Loc.En("lumen.heal_e_n_restore_energy")),
            new("hurt", 2, 2, true, Loc.En("lumen.hurt_e_n_lose_energy")),
            new("bleed", 2, 2, true, Loc.En("lumen.bleed_e_n_add_bleeding")),
            new("pain", 2, 2, true, Loc.En("lumen.pain_e_n_add_pain")),
            new("knockout", 2, 2, true, Loc.En("lumen.knockout_e_cycles_unconscious_for_a")),
            new("hold", 2, 2, true, Loc.En("lumen.hold_e_cycles_held_in_place")),
            new("give", 2, 3, true, Loc.En("lumen.give_e_type_material_a_new")),
            new("take", 2, 2, true, Loc.En("lumen.take_e_type_remove_one_item")),
            new("attack", 2, 2, true, Loc.En("lumen.attack_attacker_target_attacker_turns_on")),
            new("hostile", 1, 1, true, Loc.En("lumen.hostile_e_e_becomes_hostile_to")),
            new("calm", 1, 1, true, Loc.En("lumen.calm_e_e_stops_being_hostile")),
            new("learnspell", 2, 2, true, Loc.En("lumen.learnspell_e_spell")),
            new("startquest", 1, 1, true, "startquest(\"id\")"),
            new("completequest", 1, 1, true, "completequest(\"id\")"),
            new("dialogue", 2, 2, true, Loc.En("lumen.dialogue_e_id_e_s_conversation")),
            new("cutscene", 1, 1, true, Loc.En("lumen.cutscene_id_plays_one_of_the")),
            // reading anything in the realm
            new("type", 1, 1, false, Loc.En("lumen.type_e_person_item_location_structure")),
            new("get", 2, 2, false, Loc.En("lumen.get_e_field_one_of_e")),
            new("fields", 1, 1, false, Loc.En("lumen.fields_e_the_names_get_set")),
            new("find", 1, 1, false, Loc.En("lumen.find_name_the_person_item_or")),
            new("place", 1, 1, false, Loc.En("lumen.place_e_the_location_e_is")),
            new("locations", 0, 0, false, Loc.En("lumen.locations_how_many_locations_the_realm")),
            new("locationat", 1, 1, false, Loc.En("lumen.locationat_i_the_i_th_location")),
            new("people", 1, 1, false, Loc.En("lumen.people_place_how_many_people_are")),
            new("person", 2, 2, false, Loc.En("lumen.person_place_i_the_i_th")),
            new("items", 1, 1, false, Loc.En("lumen.items_place_how_many_items_are")),
            new("item", 2, 2, false, Loc.En("lumen.item_place_i_the_i_th")),
            // creating, changing and removing
            new("spawn", 2, 4, true, Loc.En("lumen.spawn_race_place_role_level_a")),
            new("create", 2, 3, true, Loc.En("lumen.create_type_where_material_a_new")),
            new("set", 3, 3, true, Loc.En("lumen.set_e_field_value_change_one")),
            new("move", 2, 2, true, Loc.En("lumen.move_e_where_an_item_to")),
            new("destroy", 1, 1, true, Loc.En("lumen.destroy_e_an_item_is_gone")),
        };

        static readonly Dictionary<string, (int index, LumenBuiltin b)> _byName =
            All.Select((b, i) => (b, i)).ToDictionary(x => x.b.Name, x => (x.i, x.b));

        public static bool TryGet(string name, out int index, out LumenBuiltin b)
        {
            if (_byName.TryGetValue(name, out var x))
            {
                index = x.index;
                b = x.b;
                return true;
            }
            index = -1; b = null; return false;
        }
    }

    // lexer

    enum Tok { Num, Str, Ident, Kw, Op, NewLine, End }

    readonly record struct Token(Tok Kind, string Text, long Num, int Line, int Col);

    static class Lexer
    {
        public static readonly HashSet<string> Keywords = new() { "let", "var", "int", "string", "bool", "entity", "void", "function", "if", "else", "while", "for", "foreach", "in", "return", "true", "false", "null", "and", "or", "not", "break", "continue" };
        public static readonly HashSet<string> TypeWords = new() { "let", "var", "int", "string", "bool", "entity", "void", "function" };
        static readonly string[] Ops = { "..", "==", "!=", "<=", ">=", "&&", "||", "++", "--", "+=", "-=", "*=", "/=", "%=", "+", "-", "*", "/", "%", "<", ">", "=", "(", ")", "{", "}", ",", ";", "!", "?", ":" };

        public const int MaxSourceLength = 200000;

        public static List<Token> Lex(string src)
        {
            src ??= "";
            if (src.Length > MaxSourceLength)
            {
                throw new LumenError($"Script is too long ({src.Length} characters, at most {MaxSourceLength})");
            }
            var t = new List<Token>();
            int i = 0, line = 1, col = 1;
            void Adv(int n)
            {
                for (int k = 0; k < n; k++)
                {
                    if (src[i] == '\n')
                    {
                        line++;
                        col = 1;
                    }
                    else
                    {
                        col++;
                    }
                    i++;
                }
            }
            while (i < src.Length)
            {
                char c = src[i];
                if (c == '\n')
                {
                    t.Add(new Token(Tok.NewLine, "\n", 0, line, col));
                    Adv(1);
                    continue;
                }
                if (char.IsWhiteSpace(c))
                {
                    Adv(1);
                    continue;
                }
                if (c == '/' && i + 1 < src.Length && src[i + 1] == '/')
                {
                    while (i < src.Length && src[i] != '\n') Adv(1);
                    continue;
                }
                if (c == '/' && i + 1 < src.Length && src[i + 1] == '*')
                {
                    int bl = line, bc = col; Adv(2);
                    while (i < src.Length && !(src[i] == '*' && i + 1 < src.Length && src[i + 1] == '/')) Adv(1);
                    if (i >= src.Length)
                    {
                        throw new LumenError(Loc.En("lumen.unfinished_comment"), bl, bc);
                    }
                    Adv(2); continue;
                }
                if (c == '#')
                {
                    while (i < src.Length && src[i] != '\n') Adv(1);
                    continue;
                }
                int l = line, cc = col;
                if (char.IsDigit(c))
                {
                    int s = i; while (i < src.Length && char.IsDigit(src[i])) Adv(1);
                    if (!long.TryParse(src.AsSpan(s, i - s), NumberStyles.None, CultureInfo.InvariantCulture, out long n) || n > int.MaxValue)
                    {
                        throw new LumenError(Loc.En("lumen.number_is_too_big"), l, cc);
                    }
                    t.Add(new Token(Tok.Num, src.Substring(s, i - s), n, l, cc));
                    continue;
                }
                if (char.IsLetter(c) || c == '_')
                {
                    int s = i; while (i < src.Length && (char.IsLetterOrDigit(src[i]) || src[i] == '_')) Adv(1);
                    string w = src.Substring(s, i - s);
                    // a type word right before '(' is a call (entity("id") is a builtin as well as a type)
                    int q = i; while (q < src.Length && (src[q] == ' ' || src[q] == '	')) q++;
                    bool call = q < src.Length && src[q] == '(' && TypeWords.Contains(w) && w is not ("void" or "function");
                    t.Add(new Token(Keywords.Contains(w) && !call ? Tok.Kw : Tok.Ident, w, 0, l, cc));
                    continue;
                }
                if (c == '"')
                {
                    Adv(1);
                    var sb = new StringBuilder();
                    while (true)
                    {
                        if (i >= src.Length || src[i] == '\n')
                        {
                            throw new LumenError(Loc.En("lumen.unfinished_text_missing"), l, cc);
                        }
                        char d = src[i];
                        if (d == '"')
                        {
                            Adv(1);
                            break;
                        }
                        if (d == '\\' && i + 1 < src.Length)
                        {
                            char e = src[i + 1];
                            sb.Append(e switch { 'n' => '\n', 't' => ' ', '"' => '"', '\\' => '\\', _ => throw new LumenError($"Unknown escape \\{e}", line, col) });
                            Adv(2); continue;
                        }
                        sb.Append(d); Adv(1);
                    }
                    t.Add(new Token(Tok.Str, sb.ToString(), 0, l, cc));
                    continue;
                }
                var op = Ops.FirstOrDefault(o => string.CompareOrdinal(src, i, o, 0, o.Length) == 0);
                if (op == null)
                {
                    throw new LumenError($"Unexpected character '{c}'", l, cc);
                }
                t.Add(new Token(Tok.Op, op, 0, l, cc));
                Adv(op.Length);
            }
            t.Add(new Token(Tok.End, "", 0, line, col));
            return t;
        }
    }

    // bytecode

    public enum Op : byte
    {
        Num, Str, True, False, Null, Load, Store, Pop, Dup,
        Add, Sub, Mul, Div, Mod, Neg, Not, Eq, Ne, Lt, Le, Gt, Ge,
        Jmp, JmpFalse, JmpTrue, Call, Return, ReturnValue,
        LoadG, StoreG, CallUser,
    }

    public sealed class LumenFunction
    {
        public string Name;
        public int Entry, Params, Locals;
        public List<string> LocalNames = new();
    }

    public sealed class LumenProgram
    {
        public List<int> Code = new();          // op, operand pairs
        public List<string> Strings = new();
        public List<string> Variables = new();   // slot names (context variables first)
        public List<string> Calls = new();       // builtin names used (for analysis)
        public List<string> FlagsSet = new();    // setflag("literal", ...) names, for the quest dead-end check
        public List<string> FlagsRead = new();
        public List<LumenFunction> Functions = new();
        public string Source = "";
        public int SourceLines;
    }

    // compiler

    // Recursive-descent parser that emits bytecode directly
    public sealed class LumenCompiler
    {
        public const int MaxNesting = 32;

        readonly List<Token> _t;
        int _p;
        readonly LumenProgram _prog = new();
        readonly Dictionary<string, int> _slots = new();
        Stack<(List<int> breaks, List<int> continues, int top)> _loops = new();
        int _depth;
        // the function being compiled
        LumenFunction _fn;
        Dictionary<string, int> _locals;
        // functions written in the script, found before compiling
        readonly Dictionary<string, (int index, int args)> _fns = new();

        LumenCompiler(List<Token> tokens, IEnumerable<string> context)
        {
            _t = tokens;
            foreach (var c in context) Slot(c, declare: true);
            FindFunctions();
        }

        void FindFunctions()
        {
            int depth = 0;
            for (int i = 0; i + 2 < _t.Count; i++)
            {
                var k = _t[i];
                if (k.Kind == Tok.Op && k.Text == "{")
                {
                    depth++;
                }
                else if (k.Kind == Tok.Op && k.Text == "}")
                {
                    depth--;
                }
                if (depth != 0 || k.Kind != Tok.Kw || !Lexer.TypeWords.Contains(k.Text) || _t[i + 1].Kind != Tok.Ident || !(_t[i + 2].Kind == Tok.Op && _t[i + 2].Text == "("))
                {
                    continue;
                }
                string name = _t[i + 1].Text;
                if (LumenBuiltins.TryGet(name, out _, out _))
                {
                    throw new LumenError($"'{name}' is a builtin; give your function another name", _t[i + 1].Line, _t[i + 1].Col);
                }
                if (_fns.ContainsKey(name))
                {
                    throw new LumenError($"There are two functions called '{name}'", _t[i + 1].Line, _t[i + 1].Col);
                }
                // parameters
                int args = 0, j = i + 3;
                if (!(_t[j].Kind == Tok.Op && _t[j].Text == ")"))
                {
                    args = 1;
                    for (; j < _t.Count && !(_t[j].Kind == Tok.Op && _t[j].Text == ")"); j++)
                        if (_t[j].Kind == Tok.Op && _t[j].Text == ",")
                        {
                            args++;
                        }
                }
                _fns[name] = (_prog.Functions.Count, args);
                _prog.Functions.Add(new LumenFunction { Name = name, Params = args });
            }
        }

        public static LumenProgram Compile(string source, params string[] context)
        {
            var c = new LumenCompiler(Lexer.Lex(source), context);
            c._prog.Source = source ?? "";
            c._prog.SourceLines = (source ?? "").Count(ch => ch == '\n') + 1;
            c.Block(topLevel: true);
            c.Emit(Op.Return);
            return c._prog;
        }

        public static LumenProgram CompileExpression(string source, params string[] context)
        {
            var c = new LumenCompiler(Lexer.Lex(source), context);
            c._prog.Source = source ?? "";
            c.SkipNewLines();
            c.Expr();
            c.SkipNewLines();
            if (c.Peek.Kind != Tok.End)
            {
                throw c.Err(Loc.En("lumen.expected_the_end_of_the_condition"));
            }
            c.Emit(Op.ReturnValue);
            return c._prog;
        }

        Token Peek => _t[_p];
        Token Next() => _t[_p++];
        LumenError Err(string m) => new(m, Peek.Line, Peek.Col);
        bool Is(string text) => (Peek.Kind == Tok.Op || Peek.Kind == Tok.Kw) && Peek.Text == text;
        bool Accept(string text)
        {
            if (Is(text))
            {
                _p++;
                return true;
            }
            return false;
        }
        void Expect(string text)
        {
            if (!Accept(text))
            {
                throw Err($"Expected '{text}' but found '{Describe(Peek)}'");
            }
        }
        static string Describe(Token t) => t.Kind switch { Tok.End => Loc.En("lumen.the_end"), Tok.NewLine => Loc.En("lumen.a_new_line"), _ => t.Text };
        void SkipNewLines() { while (Peek.Kind == Tok.NewLine || Is(";")) _p++; }

        void Emit(Op op, int arg = 0) { _prog.Code.Add((int)op); _prog.Code.Add(arg); }
        int Here => _prog.Code.Count;
        int EmitJump(Op op) { Emit(op, -1); return _prog.Code.Count - 1; }
        void Patch(int at, int target) => _prog.Code[at] = target;

        int Slot(string name, bool declare)
        {
            if (_fn != null)
            {
                if (_locals.TryGetValue(name, out int ls))
                {
                    return ls;
                }
                if (!declare)
                {
                    return -1;
                }
                ls = _fn.LocalNames.Count;
                _fn.LocalNames.Add(name);
                _locals[name] = ls;
                return ls;
            }
            if (_slots.TryGetValue(name, out int s))
            {
                return s;
            }
            if (!declare)
            {
                return -1;
            }
            s = _prog.Variables.Count;
            _prog.Variables.Add(name);
            _slots[name] = s;
            return s;
        }

        bool EmitLoad(string name)
        {
            int s = Slot(name, declare: false);
            if (s >= 0)
            {
                Emit(Op.Load, s);
                return true;
            }
            if (_fn != null && _slots.TryGetValue(name, out int g))
            {
                Emit(Op.LoadG, g);
                return true;
            }
            return false;
        }
        bool EmitStore(string name)
        {
            int s = Slot(name, declare: false);
            if (s >= 0)
            {
                Emit(Op.Store, s);
                return true;
            }
            if (_fn != null && _slots.TryGetValue(name, out int g))
            {
                Emit(Op.StoreG, g);
                return true;
            }
            return false;
        }

        int Str(string s)
        {
            int i = _prog.Strings.IndexOf(s);
            if (i >= 0)
            {
                return i;
            }
            _prog.Strings.Add(s);
            return _prog.Strings.Count - 1;
        }

        void Enter()
        {
            if (++_depth > MaxNesting)
            {
                throw Err(Loc.En("lumen.nested_too_deeply"));
            }
        }
        void Leave() => _depth--;

        void Block(bool topLevel)
        {
            Enter();
            SkipNewLines();
            while (Peek.Kind != Tok.End && !(Is("}") && !topLevel))
            {
                if (Is("}"))
                {
                    throw Err("Unexpected '}'");
                }
                Statement();
                if (!(Peek.Kind == Tok.NewLine || Is(";") || Is("}") || Peek.Kind == Tok.End))
                {
                    throw Err($"Expected a new line, found '{Describe(Peek)}'");
                }
                SkipNewLines();
            }
            Leave();
        }

        void Braced()
        {
            SkipNewLinesBefore("{");
            Expect("{");
            Block(topLevel: false);
            Expect("}");
        }

        void Body()
        {
            SkipNewLinesBefore("{");
            if (Is("{"))
            {
                Braced();
                return;
            }
            SkipNewLines();
            Statement();
        }

        static object DefaultFor(string type) => type switch { "int" => 0L, "bool" => false, "string" => "", _ => null };
        void EmitDefault(string type)
        {
            switch (DefaultFor(type)) { case long: Emit(Op.Num, 0); break; case bool: Emit(Op.False); break; case string: Emit(Op.Str, Str("")); break; default: Emit(Op.Null); break; }
        }

        void Function(Token typeWord)
        {
            var name = Next();
            if (_fn != null || _depth > 1)
            {
                throw new LumenError(Loc.En("lumen.functions_are_written_at_the_top"), name.Line, name.Col);
            }
            var (index, _) = _fns[name.Text];
            var f = _prog.Functions[index];
            Expect("(");
            int skip = EmitJump(Op.Jmp);
            f.Entry = Here;
            var (outerFn, outerLocals, outerLoops) = (_fn, _locals, _loops);
            _fn = f; _locals = new Dictionary<string, int>(); _loops = new();
            if (!Is(")"))
            {
                do
                {
                    if (Peek.Kind == Tok.Kw && Lexer.TypeWords.Contains(Peek.Text))
                    {
                        _p++; // (a type is optional)
                    }
                    var pn = Next();
                    if (pn.Kind != Tok.Ident)
                    {
                        throw new LumenError(Loc.En("lumen.expected_a_parameter_name"), pn.Line, pn.Col);
                    }
                    if (_locals.ContainsKey(pn.Text))
                    {
                        throw new LumenError($"Two parameters called '{pn.Text}'", pn.Line, pn.Col);
                    }
                    Slot(pn.Text, declare: true);
                } while (Accept(","));
            }
            Expect(")");
            Braced();
            Emit(Op.Return);
            f.Locals = f.LocalNames.Count;
            (_fn, _locals, _loops) = (outerFn, outerLocals, outerLoops);
            Patch(skip, Here);
        }

        // A loop's body, with break/continue jumps patched
        void LoopBody(int continueTarget, out List<int> breaks, out List<int> continues)
        {
            _loops.Push((new List<int>(), new List<int>(), continueTarget));
            Body();
            var l = _loops.Pop();
            breaks = l.breaks; continues = l.continues;
        }

        bool TryAssignment()
        {
            if (Peek.Kind != Tok.Ident || _t[_p + 1].Kind != Tok.Op)
            {
                return false;
            }
            string op = _t[_p + 1].Text;
            if (op is not ("=" or "+=" or "-=" or "*=" or "/=" or "%=" or "++" or "--"))
            {
                return false;
            }
            var name = Next(); Next();
            if (Slot(name.Text, declare: false) < 0 && !(_fn != null && _slots.ContainsKey(name.Text)))
            {
                throw new LumenError($"'{name.Text}' is not defined (declare it with var, int, string, bool, entity or let)", name.Line, name.Col);
            }
            if (op != "=")
            {
                EmitLoad(name.Text);
            }
            if (op is "++" or "--")
            {
                Emit(Op.Num, 1);
            }
            else
            {
                Expr();
            }
            switch (op) { case "+=" or "++": Emit(Op.Add); break; case "-=" or "--": Emit(Op.Sub); break; case "*=": Emit(Op.Mul); break; case "/=": Emit(Op.Div); break; case "%=": Emit(Op.Mod); break; }
            EmitStore(name.Text);
            return true;
        }

        bool TryDeclaration()
        {
            if (!(Peek.Kind == Tok.Kw && Lexer.TypeWords.Contains(Peek.Text) && Peek.Text is not ("void" or "function")))
            {
                return false;
            }
            var type = Next();
            if (Peek.Kind == Tok.Ident && Is2("("))
            {
                Function(type);
                return true;
            }
            var name = Next();
            if (name.Kind != Tok.Ident)
            {
                throw new LumenError($"Expected a variable name after {type.Text}", name.Line, name.Col);
            }
            if (LumenBuiltins.TryGet(name.Text, out _, out _) || _fns.ContainsKey(name.Text))
            {
                throw new LumenError($"'{name.Text}' is a function and can't be a variable", name.Line, name.Col);
            }
            if (Accept("="))
            {
                Expr();
            }
            else
            {
                EmitDefault(type.Text);
            }
            Emit(Op.Store, Slot(name.Text, declare: true));
            return true;
        }
        bool Is2(string text) => _t[_p + 1].Kind == Tok.Op && _t[_p + 1].Text == text;
        void SkipNewLinesBefore(string tok)
        {
            int save = _p;
            SkipNewLines();
            if (!Is(tok))
            {
                _p = save;
            }
        }

        void Statement()
        {
            var tk = Peek;
            if (Peek.Kind == Tok.Kw && Peek.Text is "void" or "function")
            {
                var w = Next();
                if (Peek.Kind != Tok.Ident || !Is2("("))
                {
                    throw new LumenError($"Expected a function name and '(' after {w.Text}", Peek.Line, Peek.Col);
                }
                Function(w); return;
            }
            if (TryDeclaration())
            {
                return;
            }
            if (Accept("if"))
            {
                If();
                return;
            }
            if (Accept("while"))
            {
                int top = Here;
                Expr();
                int exit = EmitJump(Op.JmpFalse);
                LoopBody(top, out var breaks, out var continues);
                Emit(Op.Jmp, top);
                Patch(exit, Here);
                foreach (var b in breaks) Patch(b, Here);
                foreach (var c in continues) Patch(c, top);
                return;
            }
            if (Is("for") || Is("foreach"))
            {
                bool each = Next().Text == "foreach";
                bool paren = Accept("(");
                // for (init; cond; step) { }  - C#
                if (paren && !each && !((Peek.Kind == Tok.Ident || (Peek.Kind == Tok.Kw && Lexer.TypeWords.Contains(Peek.Text))) && LooksLikeRange()))
                {
                    if (!Is(";"))
                    {
                        if (!TryDeclaration() && !TryAssignment())
                        {
                            Expr();
                            Emit(Op.Pop);
                        }
                    }
                    Expect(";");
                    int top = Here;
                    int exit = -1;
                    if (!Is(";"))
                    {
                        Expr();
                        exit = EmitJump(Op.JmpFalse);
                    }
                    Expect(";");
                    // the step is compiled after the body: remember where it is, skip it for now
                    int stepAt = _p, depthP = 0;
                    while (!(Is(")") && depthP == 0))
                    {
                        if (Is("("))
                        {
                            depthP++;
                        }
                        if (Is(")"))
                        {
                            depthP--;
                        }
                        if (Peek.Kind == Tok.End)
                        {
                            throw Err(Loc.En("lumen.expected_to_close_the_for"));
                        }
                        _p++;
                    }
                    Expect(")");
                    _loops.Push((new List<int>(), new List<int>(), -1));
                    Body();
                    var l = _loops.Pop();
                    int step = Here;
                    int after = _p;
                    _p = stepAt;
                    if (!Is(")"))
                    {
                        if (!TryAssignment())
                        {
                            Expr();
                            Emit(Op.Pop);
                        }
                    }
                    _p = after;
                    Emit(Op.Jmp, top);
                    if (exit >= 0)
                    {
                        Patch(exit, Here);
                    }
                    foreach (var b in l.breaks) Patch(b, Here);
                    foreach (var c in l.continues) Patch(c, step);
                    return;
                }
                // for i in a..b / foreach (var i in a..b)   (b not included, as C#'s ranges)
                if (Peek.Kind == Tok.Kw && Lexer.TypeWords.Contains(Peek.Text))
                {
                    _p++;
                }
                var name = Next();
                if (name.Kind != Tok.Ident)
                {
                    throw new LumenError(Loc.En("lumen.expected_a_variable_name_in_the"), name.Line, name.Col);
                }
                Expect("in");
                int slot = Slot(name.Text, declare: true);
                Expr(); Emit(Op.Store, slot);
                Expect("..");
                int end = Slot("$end" + _p, declare: true);
                Expr(); Emit(Op.Store, end);
                if (paren)
                {
                    Expect(")");
                }
                int rtop = Here;
                Emit(Op.Load, slot); Emit(Op.Load, end); Emit(Op.Lt);
                int rexit = EmitJump(Op.JmpFalse);
                _loops.Push((new List<int>(), new List<int>(), -1));
                Body();
                var rl = _loops.Pop();
                int rstep = Here;
                Emit(Op.Load, slot); Emit(Op.Num, 1); Emit(Op.Add); Emit(Op.Store, slot);
                Emit(Op.Jmp, rtop);
                Patch(rexit, Here);
                foreach (var b in rl.breaks) Patch(b, Here);
                foreach (var c in rl.continues) Patch(c, rstep);
                return;
            }
            if (Accept("break"))
            {
                if (_loops.Count == 0)
                {
                    throw new LumenError(Loc.En("lumen.break_outside_a_loop"), tk.Line, tk.Col);
                }
                _loops.Peek().breaks.Add(EmitJump(Op.Jmp));
                return;
            }
            if (Accept("continue"))
            {
                if (_loops.Count == 0)
                {
                    throw new LumenError(Loc.En("lumen.continue_outside_a_loop"), tk.Line, tk.Col);
                }
                _loops.Peek().continues.Add(EmitJump(Op.Jmp));
                return;
            }
            if (Accept("return"))
            {
                if (Peek.Kind == Tok.NewLine || Peek.Kind == Tok.End || Is("}") || Is(";"))
                {
                    Emit(Op.Return);
                }
                else
                {
                    Expr();
                    Emit(Op.ReturnValue);
                }
                return;
            }
            // assignment or expression statement
            if (TryAssignment())
            {
                return;
            }
            Expr();
            Emit(Op.Pop);
        }

        bool LooksLikeRange()
        {
            int i = _p;
            if (_t[i].Kind == Tok.Kw && Lexer.TypeWords.Contains(_t[i].Text))
            {
                i++;
            }
            return _t[i].Kind == Tok.Ident && _t[i + 1].Kind == Tok.Kw && _t[i + 1].Text == "in";
        }

        void If()
        {
            Expr();
            int skip = EmitJump(Op.JmpFalse);
            Body();
            int save = _p;
            SkipNewLines();
            if (Accept("else"))
            {
                int end = EmitJump(Op.Jmp);
                Patch(skip, Here);
                if (Accept("if"))
                {
                    If();
                }
                else
                {
                    Body();
                }
                Patch(end, Here);
            }
            else
            {
                _p = save;
                Patch(skip, Here);
            }
        }

        // expressions, lowest precedence first
        void Expr()
        {
            Enter();
            And();
            while (Accept("or") || Accept("||"))
            {
                Emit(Op.Dup); int j = EmitJump(Op.JmpTrue); Emit(Op.Pop); And(); Patch(j, Here);
            }
            if (Accept("?"))   // cond ? a : b
            {
                int no = EmitJump(Op.JmpFalse);
                Expr();
                int end = EmitJump(Op.Jmp);
                Expect(":");
                Patch(no, Here);
                Expr();
                Patch(end, Here);
            }
            Leave();
        }
        void And()
        {
            NotExpr();
            while (Accept("and") || Accept("&&"))
            {
                Emit(Op.Dup); int j = EmitJump(Op.JmpFalse); Emit(Op.Pop); NotExpr(); Patch(j, Here);
            }
        }
        void NotExpr()
        {
            if (Accept("not") || Accept("!"))
            {
                NotExpr();
                Emit(Op.Not);
            }
            else
            {
                Compare();
            }
        }
        void Compare()
        {
            Sum();
            while (true)
            {
                Op? op = Peek.Text switch { "==" => Op.Eq, "!=" => Op.Ne, "<" => Op.Lt, "<=" => Op.Le, ">" => Op.Gt, ">=" => Op.Ge, _ => null };
                if (op == null || Peek.Kind != Tok.Op)
                {
                    return;
                }
                _p++; Sum(); Emit(op.Value);
            }
        }
        void Sum()
        {
            Product();
            while (Peek.Kind == Tok.Op && (Peek.Text == "+" || Peek.Text == "-")) { var o = Next().Text; Product(); Emit(o == "+" ? Op.Add : Op.Sub); }
        }
        void Product()
        {
            Unary();
            while (Peek.Kind == Tok.Op && (Peek.Text == "*" || Peek.Text == "/" || Peek.Text == "%")) { var o = Next().Text; Unary(); Emit(o == "*" ? Op.Mul : o == "/" ? Op.Div : Op.Mod); }
        }
        void Unary()
        {
            if (Peek.Kind == Tok.Op && Peek.Text == "-")
            {
                _p++;
                Unary();
                Emit(Op.Neg);
            }
            else
            {
                Primary();
            }
        }
        void Primary()
        {
            var tk = Next();
            switch (tk.Kind)
            {
                case Tok.Num: Emit(Op.Num, (int)tk.Num); return;
                case Tok.Str: Emit(Op.Str, Str(tk.Text)); return;
                case Tok.Kw:
                    if (tk.Text == "true")
                    {
                        Emit(Op.True);
                        return;
                    }
                    if (tk.Text == "false")
                    {
                        Emit(Op.False);
                        return;
                    }
                    if (tk.Text == "null")
                    {
                        Emit(Op.Null);
                        return;
                    }
                    break;
                case Tok.Op:
                    if (tk.Text == "(")
                    {
                        Expr();
                        Expect(")");
                        return;
                    }
                    break;
                case Tok.Ident:
                    if (Is("(") && _fns.TryGetValue(tk.Text, out var uf))
                    {
                        _p++;
                        int n = 0;
                        if (!Is(")"))
                        {
                            do { Expr(); n++; } while (Accept(","));
                        }
                        Expect(")");
                        if (n != uf.args)
                        {
                            throw new LumenError($"{tk.Text} takes {uf.args} argument(s), not {n}", tk.Line, tk.Col);
                        }
                        Emit(Op.CallUser, uf.index | (n << 16));
                        return;
                    }
                    if (Is("("))
                    {
                        _p++;
                        if (!LumenBuiltins.TryGet(tk.Text, out int index, out var b))
                        {
                            throw new LumenError($"Unknown function '{tk.Text}'", tk.Line, tk.Col);
                        }
                        int argc = 0;
                        var argStart = _p;
                        if (!Is(")"))
                        {
                            do { Expr(); argc++; } while (Accept(","));
                        }
                        Expect(")");
                        if (argc < b.MinArgs || argc > b.MaxArgs)
                        {
                            throw new LumenError($"{b.Name} takes {(b.MinArgs == b.MaxArgs ? b.MinArgs.ToString() : $"{b.MinArgs} to {b.MaxArgs}")} argument(s), not {argc}", tk.Line, tk.Col);
                        }
                        if (!_prog.Calls.Contains(b.Name))
                        {
                            _prog.Calls.Add(b.Name);
                        }
                        // record literal flag names for the quest checks
                        if ((b.Name == "setflag" || b.Name == "flag") && _t[argStart].Kind == Tok.Str)
                        {
                            (b.Name == "setflag" ? _prog.FlagsSet : _prog.FlagsRead).Add(_t[argStart].Text);
                        }
                        Emit(Op.Call, index | (argc << 16));
                        return;
                    }
                    if (!EmitLoad(tk.Text))
                    {
                        throw new LumenError($"'{tk.Text}' is not defined", tk.Line, tk.Col);
                    }
                    return;
            }
            throw new LumenError($"Unexpected '{Describe(tk)}'", tk.Line, tk.Col);
        }
    }

    // VM

    public sealed class LumenResult
    {
        public bool Ok = true;
        public string Error;
        public LumenValue Value = LumenValue.Null;
        public int Instructions;
        public int Effects;
        public int MaxStack;
    }

    public static class LumenVm
    {
        public static LumenResult Run(LumenProgram p, ILumenHost host, LumenBudget budget = null, params LumenValue[] context)
        {
            budget ??= LumenBudget.Default;
            var r = new LumenResult();
            if (p.Variables.Count > budget.Variables)
            {
                r.Ok = false;
                r.Error = Loc.En("lumen.too_many_variables_at_most", ("variables", p.Variables.Count), ("variablesB", budget.Variables));
                return r;
            }
            var vars = new LumenValue[p.Variables.Count];
            for (int i = 0; i < context.Length && i < vars.Length; i++) vars[i] = context[i];
            var stack = new LumenValue[budget.Stack];
            int sp = 0, pc = 0;
            var code = p.Code;
            var globals = vars;
            var frames = new Stack<(int ReturnPc, LumenValue[] Locals)>();
            foreach (var fn in p.Functions)
                if (fn.Locals > budget.Variables)
                {
                    r.Ok = false;
                    r.Error = Loc.En("lumen.has_too_many_variables_at_most", ("fn", fn.Name), ("locals", fn.Locals), ("variables", budget.Variables));
                    return r;
                }
            try
            {
                while (true)
                {
                    if (++r.Instructions > budget.Instructions)
                    {
                        throw new LumenError($"Ran out of time (more than {budget.Instructions} steps; is there an endless loop?)");
                    }
                    if (pc < 0 || pc + 1 >= code.Count + 1)
                    {
                        throw new LumenError(Loc.En("lumen.bad_jump"));
                    }
                    var op = (Op)code[pc]; int arg = code[pc + 1]; pc += 2;
                    switch (op)
                    {
                        case Op.Num: Push(LumenValue.Int(arg)); break;
                        case Op.Str: Push(LumenValue.String(p.Strings[arg])); break;
                        case Op.True: Push(LumenValue.True); break;
                        case Op.False: Push(LumenValue.False); break;
                        case Op.Null: Push(LumenValue.Null); break;
                        case Op.Load: Push(vars[arg]); break;
                        case Op.Store: vars[arg] = Pop(); break;
                        case Op.LoadG: Push(globals[arg]); break;
                        case Op.StoreG: globals[arg] = Pop(); break;
                        case Op.CallUser:
                        {
                            var fn = p.Functions[arg & 0xFFFF]; int argc = arg >> 16;
                            if (frames.Count >= budget.CallDepth)
                            {
                                throw new LumenError($"Too many calls inside calls (more than {budget.CallDepth}; endless recursion?)");
                            }
                            var locals = new LumenValue[Math.Max(fn.Locals, argc)];
                            for (int i = argc - 1; i >= 0; i--) locals[i] = Pop();
                            frames.Push((pc, vars));
                            vars = locals;
                            pc = fn.Entry;
                            break;
                        }
                        case Op.Pop: Pop(); break;
                        case Op.Dup: { var v = Pop(); Push(v); Push(v); break; }
                        case Op.Add:
                        {
                            var b = Pop(); var a = Pop();
                            if (a.Type == LumenType.Str || b.Type == LumenType.Str)
                            {
                                string s = a.ToString() + b.ToString();
                                if (s.Length > budget.StringLength)
                                {
                                    throw new LumenError($"Text is too long (more than {budget.StringLength} characters)");
                                }
                                Push(LumenValue.String(s));
                            }
                            else
                            {
                                Push(LumenValue.Int(unchecked(Num(a) + Num(b))));
                            }
                            break;
                        }
                        case Op.Sub: { var b = Pop(); var a = Pop(); Push(LumenValue.Int(unchecked(Num(a) - Num(b)))); break; }
                        case Op.Mul: { var b = Pop(); var a = Pop(); Push(LumenValue.Int(unchecked(Num(a) * Num(b)))); break; }
                        case Op.Div:
                            {
                                var b = Pop();
                                var a = Pop();
                                long d = Num(b);
                                if (d == 0)
                                {
                                    throw new LumenError(Loc.En("lumen.division_by_zero"));
                                }
                                Push(LumenValue.Int(Num(a) == long.MinValue && d == -1 ? long.MinValue : Num(a) / d));
                                break;
                            }
                        case Op.Mod:
                            {
                                var b = Pop();
                                var a = Pop();
                                long d = Num(b);
                                if (d == 0)
                                {
                                    throw new LumenError(Loc.En("lumen.division_by_zero"));
                                }
                                Push(LumenValue.Int(d == -1 ? 0 : Num(a) % d));
                                break;
                            }
                        case Op.Neg: Push(LumenValue.Int(unchecked(-Num(Pop())))); break;
                        case Op.Not: Push(LumenValue.Bool(!Pop().Truthy)); break;
                        case Op.Eq: { var b = Pop(); var a = Pop(); Push(LumenValue.Bool(Same(a, b))); break; }
                        case Op.Ne: { var b = Pop(); var a = Pop(); Push(LumenValue.Bool(!Same(a, b))); break; }
                        case Op.Lt: { var b = Pop(); var a = Pop(); Push(LumenValue.Bool(Cmp(a, b) < 0)); break; }
                        case Op.Le: { var b = Pop(); var a = Pop(); Push(LumenValue.Bool(Cmp(a, b) <= 0)); break; }
                        case Op.Gt: { var b = Pop(); var a = Pop(); Push(LumenValue.Bool(Cmp(a, b) > 0)); break; }
                        case Op.Ge: { var b = Pop(); var a = Pop(); Push(LumenValue.Bool(Cmp(a, b) >= 0)); break; }
                        case Op.Jmp: pc = arg; break;
                        case Op.JmpFalse:
                            if (!Pop().Truthy)
                            {
                                pc = arg;
                            }
                            break;
                        case Op.JmpTrue:
                            if (Pop().Truthy)
                            {
                                pc = arg;
                            }
                            break;
                        case Op.Call:
                        {
                            int index = arg & 0xFFFF, argc = arg >> 16;
                            var b = LumenBuiltins.All[index];
                            var args = new LumenValue[argc];
                            for (int i = argc - 1; i >= 0; i--) args[i] = Pop();
                            if (b.Effect && ++r.Effects > budget.Effects)
                            {
                                throw new LumenError($"Too many effects in one run (more than {budget.Effects})");
                            }
                            var v = Pure(b.Name, args, host, out bool handled);
                            if (!handled)
                            {
                                v = host.Call(b.Name, args);
                            }
                            if (v.Type == LumenType.Str && v.Str.Length > budget.StringLength)
                            {
                                throw new LumenError(Loc.En("lumen.text_is_too_long"));
                            }
                            Push(v);
                            break;
                        }
                        case Op.Return:
                            if (frames.Count > 0)
                            {
                                var fr = frames.Pop();
                                pc = fr.ReturnPc;
                                vars = fr.Locals;
                                Push(LumenValue.Null);
                                break;
                            }
                            return r;
                        case Op.ReturnValue:
                            if (frames.Count > 0)
                            {
                                var rv = Pop();
                                var fr = frames.Pop();
                                pc = fr.ReturnPc;
                                vars = fr.Locals;
                                Push(rv);
                                break;
                            }
                            r.Value = Pop(); return r;
                        default: throw new LumenError(Loc.En("lumen.bad_instruction"));
                    }
                }
            }
            catch (LumenError e) { r.Ok = false; r.Error = e.Message; return r; }

            void Push(LumenValue v)
            {
                if (sp >= stack.Length)
                {
                    throw new LumenError($"Too deep (stack over {budget.Stack})");
                }
                stack[sp++] = v;
                if (sp > r.MaxStack)
                {
                    r.MaxStack = sp;
                }
            }
            LumenValue Pop()
            {
                if (sp <= 0)
                {
                    throw new LumenError(Loc.En("lumen.stack_underflow"));
                }
                return stack[--sp];
            }
        }

        static long Num(LumenValue v) => v.Type switch
        {
            LumenType.Int or LumenType.Bool => v.Num,
            LumenType.Null => 0,
            _ => throw new LumenError($"Expected a number, got {v.Type.ToString().ToLowerInvariant()} '{v}'"),
        };

        static bool Same(LumenValue a, LumenValue b)
        {
            if ((a.Type == LumenType.Int || a.Type == LumenType.Bool) && (b.Type == LumenType.Int || b.Type == LumenType.Bool))
            {
                return a.Num == b.Num;
            }
            return a.Equals(b);
        }

        static int Cmp(LumenValue a, LumenValue b)
        {
            if (a.Type == LumenType.Str && b.Type == LumenType.Str)
            {
                return string.CompareOrdinal(a.Str, b.Str);
            }
            return Num(a).CompareTo(Num(b));
        }

        static LumenValue Pure(string name, LumenValue[] a, ILumenHost host, out bool handled)
        {
            handled = true;
            switch (name)
            {
                case "min": return LumenValue.Int(Math.Min(Num(a[0]), Num(a[1])));
                case "max": return LumenValue.Int(Math.Max(Num(a[0]), Num(a[1])));
                case "abs": return LumenValue.Int(Num(a[0]) == long.MinValue ? long.MaxValue : Math.Abs(Num(a[0])));
                case "len": return LumenValue.Int(a[0].ToString().Length);
                case "str": return LumenValue.String(a[0].ToString());
                case "random":
                {
                    long lo = Num(a[0]), hi = Num(a[1]);
                    if (hi < lo)
                    {
                        (lo, hi) = (hi, lo);
                    }
                    if (lo < int.MinValue / 2 || hi > int.MaxValue / 2)
                    {
                        throw new LumenError(Loc.En("lumen.random_range_is_too_wide"));
                    }
                    return LumenValue.Int(host.Random((int)lo, (int)hi));
                }
            }
            handled = false;
            return LumenValue.Null;
        }
    }

    // checking

    public sealed class LumenDryRunHost : ILumenHost
    {
        readonly SplitMix _rng;
        public readonly List<string> Trace = new();
        readonly HashSet<string> _knownIds;
        public LumenDryRunHost(int seed, IEnumerable<string> knownIds = null) { _rng = new SplitMix((ulong)seed); _knownIds = new HashSet<string>(knownIds ?? Enumerable.Empty<string>()); }

        public int Random(int lo, int hi) { int v = lo + (int)(_rng.Next() % (ulong)((long)hi - lo + 1)); Trace.Add($"random {lo} {hi} -> {v}"); return v; }

        public LumenValue Call(string name, LumenValue[] args)
        {
            Trace.Add(name + "(" + string.Join(", ", args.Select(a => a.ToString())) + ")");
            switch (name)
            {
                case "entity": return args[0].Type == LumenType.Str && (_knownIds.Count == 0 || _knownIds.Contains(args[0].Str)) ? LumenValue.Entity(1000 + (args[0].Str.Length % 97)) : LumenValue.Null;
                case "name": return LumenValue.String("Someone");
                case "energy": case "maxenergy": return LumenValue.Int(50);
                case "level": return LumenValue.Int(1);
                case "alive": case "conscious": return LumenValue.True;
                case "inparty": return LumenValue.False;
                case "has": case "take": return LumenValue.False;
                case "count": return LumenValue.Int(0);
                case "flag": return LumenValue.Null;
                case "quest": return LumenValue.String("inactive");
                case "location": return LumenValue.String("");
                case "type": return LumenValue.String(args[0].Type == LumenType.Entity ? "person" : "");
                case "get": return LumenValue.Null;
                case "fields": return LumenValue.String("name");
                case "find": case "place": case "locationat": case "person": case "item": return LumenValue.Null;
                case "locations": case "people": case "items": return LumenValue.Int(0);
                case "spawn": case "create": return LumenValue.Entity(5000 + Trace.Count);
                case "move": case "destroy": return LumenValue.True;
                default: return LumenValue.Null;
            }
        }

        sealed class SplitMix
        {
            ulong _s;
            public SplitMix(ulong seed) { _s = seed; }
            public ulong Next() { ulong z = (_s += 0x9E3779B97F4A7C15UL); z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL; z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL; return z ^ (z >> 31); }
        }
    }

    public static class LumenCheck
    {
        // the context variables each hook gets (in slot order)
        public static string[] ContextFor(string hook) => hook switch
        {
            "use" or "throw" => new[] { "self", "actor", "target" },
            "talk" or "death" or "turn" => new[] { "self", "actor" },
            "enter" => new[] { "self", "actor" },
            "complete" or "start" => new[] { "actor" },
            "choice" or "condition" => new[] { "self", "actor" },
            _ => new[] { "self", "actor" },
        };

        public static readonly HashSet<string> Hooks = new() { "use", "throw", "talk", "death", "turn", "enter", "complete", "start" };

        public static List<string> Check(string source, string hook, bool expression = false, IEnumerable<string> knownIds = null, LumenBudget budget = null)
        {
            var problems = new List<string>();
            LumenProgram p;
            try { p = expression ? LumenCompiler.CompileExpression(source, ContextFor(hook)) : LumenCompiler.Compile(source, ContextFor(hook)); }
            catch (LumenError e) { problems.Add(e.Message); return problems; }
            var ids = knownIds?.ToList();
            var ctx = ContextFor(hook).Select((_, i) => LumenValue.Entity(10 + i)).ToArray();
            var h1 = new LumenDryRunHost(12345, ids); var r1 = LumenVm.Run(p, h1, budget, ctx);
            var h2 = new LumenDryRunHost(12345, ids); var r2 = LumenVm.Run(p, h2, budget, ctx);
            if (!r1.Ok)
            {
                problems.Add(r1.Error);
            }
            else if (!r1.Value.Equals(r2.Value) || !h1.Trace.SequenceEqual(h2.Trace))
            {
                problems.Add(Loc.En("lumen.the_script_doesn_t_do_the"));
            }
            if (ids != null)
            {
                foreach (var call in h1.Trace.Where(t => t.StartsWith("entity(")))
                {
                    string id = call.Substring(7, call.Length - 8);
                    if (!ids.Contains(id))
                    {
                        problems.Add(Loc.En("lumen.entity_refers_to_something_that_isn", ("id", id)));
                    }
                }
            }
            return problems;
        }
    }
}
