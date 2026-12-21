import { createTester } from "./tester.js";
import rule from "./no-arbitrary-tailwind-values.js";

const invalid = (code) => ({ code, errors: [{ messageId: "arbitrary" }] });

createTester().run("no-arbitrary-tailwind-values", rule, {
  valid: [
    'const a = "text-sm p-4 bg-brand w-1/2";',
    'const a = "bg-[var(--brand)] text-[length:var(--size)]";',
    'const a = "grid-cols-[1fr_2fr] z-[10] content-[\'x\']";',
    'const a = "[&>svg]:size-4 data-[state=open]:p-4 aria-[expanded=true]:bg-brand";',
    'const a = "[mask-type:luminance]";',
    // Not a class: plain values and text.
    'const a = "13px"; const b = "#fff"; const c = "the bg-color is [red]";',
    "const a = `p-4 ${extra}`;",
    "const el = <div className={cn('p-4', open && 'bg-brand')} />;",
  ],
  invalid: [
    invalid('const a = "bg-[#fff]";'),
    invalid('const a = "text-[13px]";'),
    invalid('const a = "p-[3px]";'),
    invalid('const a = "p-4 -mt-[3px] text-sm";'),
    invalid('const a = "hover:bg-[#ff0000]";'),
    invalid('const a = "md:hover:w-[calc(100%-2rem)]";'),
    invalid('const a = "bg-[#fff]/50";'),
    invalid('const a = "!p-[3px]";'),
    invalid('const a = "text-[rgb(0,0,0)]";'),
    invalid('const a = "border-[oklch(0.5_0.1_20)]";'),
    invalid('const a = "h-[2rem]";'),
    invalid("const a = `p-[3px] ${extra}`;"),
    invalid("const el = <div className={cn('p-4', open && 'bg-[#fff]')} />;"),
    invalid('const el = <div className="w-[10px]" />;'),
    {
      code: 'const a = "bg-[#fff] text-[13px]";',
      errors: [{ messageId: "arbitrary" }, { messageId: "arbitrary" }],
    },
  ],
});
