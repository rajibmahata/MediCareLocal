/** The last ten digits, so "+91 00000 00001" and "0000000001" are the same number. */
export const normalizePhone = (phone: string): string => phone.replace(/\D/g, '').slice(-10);
